using ColossalFramework;
using PolyDistrict.Geometry;
using PolyDistrict.Stats;
using UnityEngine;

namespace PolyDistrict.Managers
{
    /// <summary>
    /// Collects live district statistics for a standalone custom polygon zone directly from
    /// Cities: Skylines' BuildingManager, CitizenManager, and ImmaterialResourceManager.
    /// </summary>
    public static class DistrictStatsCollector
    {
        public static DistrictStatsSnapshot Collect(CustomZoneData zone)
        {
            if (zone == null)
            {
                return DistrictStatsSnapshot.Empty;
            }

            bool hasBuildingsMgr = Singleton<BuildingManager>.exists;
            bool hasCitizenMgr = Singleton<CitizenManager>.exists;
            bool hasResourceMgr = Singleton<ImmaterialResourceManager>.exists;

            Building[] buildings = hasBuildingsMgr ? Singleton<BuildingManager>.instance.m_buildings.m_buffer : null;
            CitizenUnit[] units = hasCitizenMgr ? Singleton<CitizenManager>.instance.m_units.m_buffer : null;
            ImmaterialResourceManager irm = hasResourceMgr ? Singleton<ImmaterialResourceManager>.instance : null;

            ushort[] zoneBuildingIds = ZoneBuildingRegistry.Instance.GetBuildingsInZone(zone.Id);

            int totalBuildings = 0;
            int residential = 0;
            int commercial = 0;
            int industrial = 0;
            int office = 0;

            int population = 0;
            var behaviour = default(Citizen.BehaviourData);

            long buildingLandValueSum = 0;
            int buildingLandValueSamples = 0;

            if (buildings != null && zoneBuildingIds.Length > 0)
            {
                for (int i = 0; i < zoneBuildingIds.Length; i++)
                {
                    ushort buildingId = zoneBuildingIds[i];
                    if (buildingId == 0 || buildingId >= buildings.Length) continue;

                    Building b = buildings[buildingId];
                    if ((b.m_flags & Building.Flags.Created) == 0 || (b.m_flags & Building.Flags.Deleted) != 0)
                    {
                        continue;
                    }

                    totalBuildings++;

                    BuildingInfo info = b.Info;
                    if (info != null && info.m_class != null)
                    {
                        switch (info.m_class.m_service)
                        {
                            case ItemClass.Service.Residential:
                                residential++;
                                break;
                            case ItemClass.Service.Commercial:
                                commercial++;
                                break;
                            case ItemClass.Service.Industrial:
                            case ItemClass.Service.PlayerIndustry:
                                industrial++;
                                break;
                            case ItemClass.Service.Office:
                                office++;
                                break;
                        }
                    }

                    if (irm != null)
                    {
                        irm.CheckLocalResource(ImmaterialResourceManager.Resource.LandValue, b.m_position, out int localLv);
                        if (localLv > 0)
                        {
                            buildingLandValueSum += localLv;
                            buildingLandValueSamples++;
                        }
                    }

                    if (units != null && b.m_citizenUnits != 0)
                    {
                        uint unitId = b.m_citizenUnits;
                        int guard = 0;
                        while (unitId != 0 && unitId < units.Length && guard < units.Length)
                        {
                            guard++;
                            CitizenUnit unit = units[unitId];
                            if ((unit.m_flags & CitizenUnit.Flags.Home) != 0)
                            {
                                int aliveCount = 0;
                                int totalCount = 0;
                                unit.GetCitizenHomeBehaviour(ref behaviour, ref aliveCount, ref totalCount);
                                population += aliveCount;
                            }
                            unitId = unit.m_nextUnit;
                        }
                    }
                }
            }

            int averageLandValue = 0;
            bool landValueFromBuildings = false;

            if (buildingLandValueSamples > 0)
            {
                averageLandValue = DistrictStatsCalculator.ComputeRoundedLandValue(buildingLandValueSum, buildingLandValueSamples);
                landValueFromBuildings = true;
            }
            else if (irm != null)
            {
                averageLandValue = SamplePolygonAreaLandValue(irm, zone);
                landValueFromBuildings = false;
            }

            return new DistrictStatsSnapshot(
                population: population,
                totalBuildings: totalBuildings,
                residentialBuildings: residential,
                commercialBuildings: commercial,
                industrialBuildings: industrial,
                officeBuildings: office,
                averageLandValue: averageLandValue,
                landValueFromBuildings: landValueFromBuildings,
                childCount: behaviour.m_childCount,
                teenCount: behaviour.m_teenCount,
                youngCount: behaviour.m_youngCount,
                adultCount: behaviour.m_adultCount,
                seniorCount: behaviour.m_seniorCount,
                uneducatedCount: behaviour.m_educated0Count,
                educatedCount: behaviour.m_educated1Count,
                wellEducatedCount: behaviour.m_educated2Count,
                highlyEducatedCount: behaviour.m_educated3Count);
        }

        private static int SamplePolygonAreaLandValue(ImmaterialResourceManager irm, CustomZoneData zone)
        {
            Polygon2D poly = zone.Polygon;
            if (poly == null) return 0;

            const float cellSize = ImmaterialResourceManager.RESOURCEGRID_CELL_SIZE;
            const int gridRes = ImmaterialResourceManager.RESOURCEGRID_RESOLUTION;
            const float halfGrid = gridRes * 0.5f;

            int minGx = Mathf.Clamp(Mathf.FloorToInt(poly.MinX / cellSize + halfGrid), 0, gridRes - 1);
            int maxGx = Mathf.Clamp(Mathf.CeilToInt(poly.MaxX / cellSize + halfGrid), 0, gridRes - 1);
            int minGz = Mathf.Clamp(Mathf.FloorToInt(poly.MinZ / cellSize + halfGrid), 0, gridRes - 1);
            int maxGz = Mathf.Clamp(Mathf.CeilToInt(poly.MaxZ / cellSize + halfGrid), 0, gridRes - 1);

            long sumAll = 0;
            int countAll = 0;
            long sumPositive = 0;
            int countPositive = 0;

            for (int gz = minGz; gz <= maxGz; gz++)
            {
                float cz = (gz - halfGrid + 0.5f) * cellSize;
                for (int gx = minGx; gx <= maxGx; gx++)
                {
                    float cx = (gx - halfGrid + 0.5f) * cellSize;
                    if (!poly.Contains(cx, cz)) continue;

                    irm.CheckLocalResource(ImmaterialResourceManager.Resource.LandValue, new Vector3(cx, 0f, cz), out int lv);
                    sumAll += lv;
                    countAll++;
                    if (lv > 0)
                    {
                        sumPositive += lv;
                        countPositive++;
                    }
                }
            }

            if (countPositive > 0)
            {
                return DistrictStatsCalculator.ComputeRoundedLandValue(sumPositive, countPositive);
            }

            if (countAll > 0)
            {
                return DistrictStatsCalculator.ComputeRoundedLandValue(sumAll, countAll);
            }

            // Tiny polygon smaller than one 38.4m resource grid cell: fall back to interior label anchor
            irm.CheckLocalResource(
                ImmaterialResourceManager.Resource.LandValue,
                new Vector3(zone.LabelAnchor.X, 0f, zone.LabelAnchor.Z),
                out int anchorLv);
            return anchorLv > 0 ? anchorLv : 0;
        }
    }
}
