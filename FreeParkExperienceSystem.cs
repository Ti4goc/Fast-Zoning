using System;
using System.Collections.Generic;
using Game;
using Game.Agents;
using Game.Areas;
using Game.City;
using Game.Policies;
using Game.Prefabs;
using Game.Simulation;
using Unity.Collections;
using Unity.Entities;

namespace FastZoningLocal
{
    /// <summary>
    /// Vanilla records reviews for free parks, but its Burst visitor job only awards
    /// experience after a paid visit. This system grants the normal point-based,
    /// rating- and park-policy-adjusted experience for new free-entry reviews.
    /// Profitability is omitted because a free park cannot earn ticket revenue.
    /// </summary>
    public sealed partial class FreeParkExperienceSystem : GameSystemBase
    {
        private struct ReviewStamp : IEquatable<ReviewStamp>
        {
            public uint Frame;
            public Entity Reviewer;
            public ushort RawPoints;
            public ushort EffectivePoints;
            public int EntryFee;
            public float Score;

            public static ReviewStamp From(LeisureDistrictReview review)
            {
                return new ReviewStamp
                {
                    Frame = review.m_Frame,
                    Reviewer = review.m_Reviewer,
                    RawPoints = review.m_RawLeisurePoints,
                    EffectivePoints = review.m_EffectiveLeisurePoints,
                    EntryFee = review.m_Trace.m_EntryFee,
                    Score = review.m_Score
                };
            }

            public bool Equals(ReviewStamp other)
            {
                return Frame == other.Frame && Reviewer == other.Reviewer &&
                    RawPoints == other.RawPoints && EffectivePoints == other.EffectivePoints &&
                    EntryFee == other.EntryFee && Score.Equals(other.Score);
            }
        }

        private struct ExperienceKey : IEquatable<ExperienceKey>
        {
            public Entity Park;
            public LeisureType Type;

            public bool Equals(ExperienceKey other) => Park == other.Park && Type == other.Type;
            public override bool Equals(object obj) => obj is ExperienceKey other && Equals(other);
            public override int GetHashCode()
            {
                unchecked { return (Park.GetHashCode() * 397) ^ (int)Type; }
            }
        }

        private struct TypeWeight
        {
            public LeisureType Type;
            public int Points;
        }

        private EntityQuery m_ParksQuery;
        private EntityQuery m_LeisureConfigQuery;
        private EntityQuery m_DistrictConfigQuery;
        private CitySystem m_CitySystem;
        private CityLeisureStatisticsSystem m_CityLeisureStatisticsSystem;
        private readonly Dictionary<Entity, List<ReviewStamp>> m_ReviewSnapshots =
            new Dictionary<Entity, List<ReviewStamp>>();
        private readonly Dictionary<ExperienceKey, double> m_FractionalExperience =
            new Dictionary<ExperienceKey, double>();

        protected override void OnCreate()
        {
            base.OnCreate();
            m_ParksQuery = GetEntityQuery(
                ComponentType.ReadOnly<LeisureDistrict>(),
                ComponentType.ReadOnly<LeisureDistrictReview>(),
                ComponentType.ReadOnly<LeisureTypePoints>());
            m_LeisureConfigQuery = GetEntityQuery(ComponentType.ReadOnly<LeisureConfigData>());
            m_DistrictConfigQuery = GetEntityQuery(ComponentType.ReadOnly<LeisureDistrictConfigData>());
            m_CitySystem = World.GetOrCreateSystemManaged<CitySystem>();
            m_CityLeisureStatisticsSystem = World.GetOrCreateSystemManaged<CityLeisureStatisticsSystem>();
        }

        protected override void OnUpdate()
        {
            if (m_ParksQuery.IsEmptyIgnoreFilter || m_LeisureConfigQuery.IsEmptyIgnoreFilter ||
                m_DistrictConfigQuery.IsEmptyIgnoreFilter)
                return;

            // AreaVisitorEventSystem schedules a Burst job. The system order ensures
            // its review writes are complete before this managed reader runs.
            CheckedStateRef.CompleteDependency();

            EntityManager manager = EntityManager;
            LeisureConfigData leisureConfig = m_LeisureConfigQuery.GetSingleton<LeisureConfigData>();
            LeisureDistrictConfigData districtConfig =
                m_DistrictConfigQuery.GetSingleton<LeisureDistrictConfigData>();
            Entity city = m_CitySystem.City;
            CityLeisureStatisticsSystem.Writer cityStatistics =
                m_CityLeisureStatisticsSystem.GetWriter(out var statisticsDependencies);
            statisticsDependencies.Complete();

            using (NativeArray<Entity> parks = m_ParksQuery.ToEntityArray(Allocator.Temp))
            {
                for (int parkIndex = 0; parkIndex < parks.Length; parkIndex++)
                {
                    Entity park = parks[parkIndex];
                    DynamicBuffer<LeisureDistrictReview> reviews =
                        manager.GetBuffer<LeisureDistrictReview>(park, true);
                    ProcessReviews(park, reviews, leisureConfig, districtConfig, city, ref cityStatistics);
                }
            }

            PruneDeletedParks(manager);
        }

        private void ProcessReviews(Entity park, DynamicBuffer<LeisureDistrictReview> reviews,
            LeisureConfigData leisureConfig, LeisureDistrictConfigData districtConfig, Entity city,
            ref CityLeisureStatisticsSystem.Writer cityStatistics)
        {
            var current = new List<ReviewStamp>(reviews.Length);
            for (int i = 0; i < reviews.Length; i++)
                current.Add(ReviewStamp.From(reviews[i]));

            if (!m_ReviewSnapshots.TryGetValue(park, out List<ReviewStamp> previous))
            {
                // Do not pay out experience for history that predates this mod session.
                m_ReviewSnapshots.Add(park, current);
                return;
            }

            int overlap = FindSuffixPrefixOverlap(previous, current);
            int firstNew = overlap;
            if (previous.Count == 0)
            {
                firstNew = 0;
            }
            else if (overlap == 0)
            {
                // Covers a capped review buffer that replaced older entries between
                // updates. Only use reviews newer than the last observed simulation frame.
                uint previousFrame = previous[previous.Count - 1].Frame;
                firstNew = current.Count;
                for (int i = 0; i < current.Count; i++)
                {
                    if (current[i].Frame > previousFrame)
                    {
                        firstNew = i;
                        break;
                    }
                }

                // If entries changed in-place during the same frame, use the common
                // prefix to recognize the newly appended tail without replaying history.
                if (firstNew == current.Count)
                {
                    int commonPrefix = 0;
                    while (commonPrefix < previous.Count && commonPrefix < current.Count &&
                        previous[commonPrefix].Equals(current[commonPrefix]))
                        commonPrefix++;
                    if (commonPrefix > 0 && commonPrefix < current.Count)
                        firstNew = commonPrefix;
                }
            }

            bool freeEntry = IsFreeEntry(park, districtConfig.m_FreeEntryPolicy);
            for (int i = firstNew; freeEntry && i < reviews.Length; i++)
            {
                LeisureDistrictReview review = reviews[i];
                GrantFreeVisitExperience(park, review, leisureConfig, districtConfig, city,
                    ref cityStatistics);
            }

            m_ReviewSnapshots[park] = current;
        }

        private bool IsFreeEntry(Entity park, Entity freeEntryPolicy)
        {
            if (freeEntryPolicy == Entity.Null || !EntityManager.HasBuffer<Policy>(park))
                return false;

            DynamicBuffer<Policy> policies = EntityManager.GetBuffer<Policy>(park, true);
            for (int i = 0; i < policies.Length; i++)
            {
                Policy policy = policies[i];
                if (policy.m_Policy == freeEntryPolicy &&
                    (policy.m_Flags & PolicyFlags.Active) != 0)
                    return true;
            }

            return false;
        }

        private static int FindSuffixPrefixOverlap(List<ReviewStamp> previous, List<ReviewStamp> current)
        {
            int maxOverlap = Math.Min(previous.Count, current.Count);
            for (int length = maxOverlap; length > 0; length--)
            {
                int previousStart = previous.Count - length;
                bool matches = true;
                for (int i = 0; i < length; i++)
                {
                    if (!previous[previousStart + i].Equals(current[i]))
                    {
                        matches = false;
                        break;
                    }
                }
                if (matches)
                    return length;
            }
            return 0;
        }

        private void GrantFreeVisitExperience(Entity park, LeisureDistrictReview review,
            LeisureConfigData leisureConfig, LeisureDistrictConfigData districtConfig, Entity city,
            ref CityLeisureStatisticsSystem.Writer cityStatistics)
        {
            if (!EntityManager.HasBuffer<LeisureTypePoints>(park))
                return;

            DynamicBuffer<LeisureTypePoints> typePoints =
                EntityManager.GetBuffer<LeisureTypePoints>(park, true);
            var weights = new List<TypeWeight>(typePoints.Length);
            long totalWeight = 0;
            // This buffer follows LeisureTypeLevelSystem.kTrackedLeisureTypes order,
            // not the full LeisureType enum order.
            int typeCount = Math.Min(typePoints.Length,
                LeisureTypeLevelSystem.kTrackedLeisureTypes.Length);
            for (int i = 0; i < typePoints.Length && i < typeCount; i++)
            {
                int points = Math.Max(0, typePoints[i].m_Points);
                if (points == 0)
                    continue;

                weights.Add(new TypeWeight
                {
                    Type = LeisureTypeLevelSystem.kTrackedLeisureTypes[i],
                    Points = points
                });
                totalWeight += points;
            }

            if (totalWeight <= 0 || review.m_EffectiveLeisurePoints <= 0)
                return;

            float ratingMultiplier = LeisureReviewUtils.GetRatingMultiplier(
                leisureConfig, review.m_Score);
            float tierMultiplier = GetParkTierMultiplier(park, districtConfig);
            float experienceMultiplier = ratingMultiplier * tierMultiplier;

            if (EntityManager.HasBuffer<DistrictModifier>(park))
            {
                DynamicBuffer<DistrictModifier> modifiers = EntityManager.GetBuffer<DistrictModifier>(park, true);
                AreaUtils.ApplyModifier(ref experienceMultiplier, modifiers, DistrictModifierType.ParkExperience);
            }

            double totalExperience = review.m_EffectiveLeisurePoints *
                leisureConfig.m_ExperiencePerLeisurePoint * Math.Max(0f, experienceMultiplier);
            if (totalExperience <= 0d)
                return;

            bool hasParkExperience = EntityManager.HasBuffer<LeisureTypeExperience>(park);
            DynamicBuffer<LeisureTypeExperience> parkExperience = hasParkExperience
                ? EntityManager.GetBuffer<LeisureTypeExperience>(park)
                : default;

            bool hasCityExperience = city != Entity.Null && EntityManager.Exists(city) &&
                EntityManager.HasBuffer<LeisureTypeLevel>(city);
            DynamicBuffer<LeisureTypeLevel> cityExperience = hasCityExperience
                ? EntityManager.GetBuffer<LeisureTypeLevel>(city)
                : default;

            for (int i = 0; i < weights.Count; i++)
            {
                TypeWeight weight = weights[i];
                var key = new ExperienceKey { Park = park, Type = weight.Type };
                m_FractionalExperience.TryGetValue(key, out double remainder);

                double earned = totalExperience * weight.Points / totalWeight + remainder;
                double weightShare = (double)weight.Points / totalWeight;
                float rawExperience = (float)(review.m_RawLeisurePoints *
                    leisureConfig.m_ExperiencePerLeisurePoint * weightShare);
                float effectiveExperience = (float)(review.m_EffectiveLeisurePoints *
                    leisureConfig.m_ExperiencePerLeisurePoint * weightShare);
                cityStatistics.AddExperience(weight.Type, new LeisureExperienceBreakdown
                {
                    m_Appeal = rawExperience,
                    m_Efficiency = effectiveExperience - rawExperience,
                    m_Rating = effectiveExperience * (ratingMultiplier - 1f),
                    m_Profitability = 0f,
                    m_Policies = effectiveExperience * (experienceMultiplier - ratingMultiplier)
                });

                uint wholeExperience = (uint)Math.Min(uint.MaxValue, Math.Floor(earned));
                m_FractionalExperience[key] = earned - wholeExperience;
                if (wholeExperience == 0)
                    continue;

                if (hasParkExperience)
                    AddParkExperience(parkExperience, weight.Type, wholeExperience);
                if (hasCityExperience)
                    AddCityExperience(cityExperience, weight.Type, wholeExperience);
            }
        }

        private float GetParkTierMultiplier(Entity park, LeisureDistrictConfigData districtConfig)
        {
            if (EntityManager.HasBuffer<Policy>(park))
            {
                DynamicBuffer<Policy> policies = EntityManager.GetBuffer<Policy>(park, true);
                for (int i = 0; i < policies.Length; i++)
                {
                    Policy policy = policies[i];
                    if ((policy.m_Flags & PolicyFlags.Active) == 0 ||
                        !EntityManager.HasComponent<ParkTierData>(policy.m_Policy))
                        continue;

                    float activeMultiplier = EntityManager.GetComponentData<ParkTierData>(policy.m_Policy)
                        .m_ExperienceMultiplier;
                    return activeMultiplier > 0f ? activeMultiplier : 1f;
                }
            }

            Entity defaultTier = districtConfig.m_DefaultParkTierPolicy;
            if (defaultTier != Entity.Null && EntityManager.HasComponent<ParkTierData>(defaultTier))
            {
                float defaultMultiplier = EntityManager.GetComponentData<ParkTierData>(defaultTier)
                    .m_ExperienceMultiplier;
                return defaultMultiplier > 0f ? defaultMultiplier : 1f;
            }

            return 1f;
        }

        private static void AddParkExperience(DynamicBuffer<LeisureTypeExperience> experience,
            LeisureType type, uint amount)
        {
            for (int i = 0; i < experience.Length; i++)
            {
                if (experience[i].m_LeisureType != type)
                    continue;

                LeisureTypeExperience value = experience[i];
                value.m_Count = (uint)Math.Min(uint.MaxValue, (ulong)value.m_Count + amount);
                experience[i] = value;
                return;
            }

            experience.Add(new LeisureTypeExperience { m_LeisureType = type, m_Count = amount });
        }

        private static void AddCityExperience(DynamicBuffer<LeisureTypeLevel> experience,
            LeisureType type, uint amount)
        {
            for (int i = 0; i < experience.Length; i++)
            {
                if (experience[i].m_LeisureType != type)
                    continue;

                LeisureTypeLevel value = experience[i];
                value.m_TotalExperience = (uint)Math.Min(uint.MaxValue, (ulong)value.m_TotalExperience + amount);
                experience[i] = value;
                return;
            }

            experience.Add(new LeisureTypeLevel
            {
                m_LeisureType = type,
                m_AchievedLevel = 0,
                m_TotalExperience = amount
            });
        }

        private void PruneDeletedParks(EntityManager manager)
        {
            List<Entity> stale = null;
            foreach (Entity park in m_ReviewSnapshots.Keys)
            {
                if (manager.Exists(park))
                    continue;
                stale ??= new List<Entity>();
                stale.Add(park);
            }

            if (stale == null)
                return;

            foreach (Entity park in stale)
            {
                m_ReviewSnapshots.Remove(park);
                var staleExperience = new List<ExperienceKey>();
                foreach (ExperienceKey key in m_FractionalExperience.Keys)
                {
                    if (key.Park == park)
                        staleExperience.Add(key);
                }
                foreach (ExperienceKey key in staleExperience)
                    m_FractionalExperience.Remove(key);
            }
        }
    }
}
