using System;
using System.Collections.Generic;
using UnityEngine;

namespace RIS.Scenarios.City
{
    /// <summary>Parameters of the city.</summary>
    [CreateAssetMenu(menuName = "RIS/City config", fileName = "CityConfig")]
    public sealed class CityConfig : ScriptableObject
    {
        public const int Blocks = 3;

        [Header("Area and streets")]
        public double SizeX = 240;
        public double SizeY = 60;
        [Tooltip("Facade to facade, also the cross streets.")] public double StreetWidth = 20;
        public double SidewalkWidth = 3.5;
        public double KerbHeight = 0.15;
        [Tooltip("Centre line of the street in block 1.")] public double Street1Y = 20;
        [Tooltip("Centre line of the street in blocks 2 and 3.")] public double Street2Y = 40;

        [Header("Drone corridor (kept free except for the crane arm)")]
        public double CorridorWidth = 8;
        public double CorridorFrom = 12;
        public double CorridorTo = 20;

        [Header("Buildings")]
        public double MinHeight = 25;
        public double MaxHeight = 60;
        [Tooltip("Largest height / depth: no thin towers on the shallow lots.")] public double MaxSlenderness = 4;
        [Tooltip("Mean width of a lot along the street.")] public double LotWidth = 16;
        public double FloorHeight = 3.5;
        [Range(0, 1)] public double GlassShare = 0.4;
        [Tooltip("Share of the concrete buildings with balconies.")] [Range(0, 1)] public double BalconyShare = 0.6;
        public double BalconyDepth = 1.4;
        [Tooltip("The large balcony beside the corridor in block 3.")] public double TerraceDepth = 4;
        public double TerraceHeight = 15;

        [Header("Hub (block 1) and clinic (block 3): low roof with pad at the street, tower behind")]
        public double LandmarkWidth = 22;
        public double PodiumDepth = 14;
        [Tooltip("Below the hover height of 15 m.")] public double HubRoof = 9;
        public double ClinicRoof = 12;
        public double PadSize = 6;

        [Header("Construction site with crane (block 2)")]
        public double SiteWidth = 20;
        [Tooltip("Lower edge of the crane arm; the drone passes below it.")] public double CraneArmHeight = 17;
        [Tooltip("Free distance between the end of the arm and the facade on the other side.")] public double CraneArmGap = 2;

        [Header("Street furniture")]
        public double LampHeight = 8;
        [Tooltip("Per side; the two sides are staggered by half of it.")] public double LampSpacing = 20;

        [Header("GNSS")]
        [Tooltip("No GNSS in the street where the buildings on both sides are at least this high.")] public double CanyonHeight = 35;

        [Header("Random (lots, heights, facades, lit windows); 150 gives one street canyon, in block 3")]
        public long Seed = 150;

        // ---- derived ----
        public double BlockLength => (SizeX - (Blocks - 1) * StreetWidth) / Blocks;
        public double RoadHalf => StreetWidth / 2 - SidewalkWidth;
        /// <summary>Blocks and crossings count from 0.</summary>
        public double BlockFrom(int block) => block * (BlockLength + StreetWidth);
        public double BlockTo(int block) => BlockFrom(block) + BlockLength;
        public double CrossX(int crossing) => BlockTo(crossing) + StreetWidth / 2;
        public double StreetY(int block) => block == 0 ? Street1Y : Street2Y;

        /// <summary>Raised when a value changes in the inspector.</summary>
        public event Action Changed;

        private void OnValidate() => Changed?.Invoke();

        /// <summary>Problems that make the city impossible (empty = valid).</summary>
        public List<string> Validate()
        {
            var e = new List<string>();
            void Check(bool ok, string msg) { if (!ok) e.Add(msg); }
            foreach (double v in new[] { SizeX, SizeY, StreetWidth, SidewalkWidth, KerbHeight, Street1Y, Street2Y, CorridorWidth, CorridorFrom, CorridorTo,
                MinHeight, MaxHeight, MaxSlenderness, LotWidth, FloorHeight, BalconyDepth, TerraceDepth, TerraceHeight, LandmarkWidth, PodiumDepth,
                HubRoof, ClinicRoof, PadSize, SiteWidth, CraneArmHeight, CraneArmGap, LampHeight, LampSpacing, CanyonHeight })
                if (!(v > 0) || double.IsInfinity(v)) { e.Add("All lengths must be positive."); return e; }

            double half = StreetWidth / 2;
            Check(GlassShare >= 0 && GlassShare <= 1 && BalconyShare >= 0 && BalconyShare <= 1, "Shares must be in 0..1.");
            Check(RoadHalf >= 3, "The road is narrower than two lanes.");
            Check(SidewalkWidth >= 1.5, "The lamp posts need a sidewalk of 1.5 m.");
            Check(KerbHeight < 0.5, "The kerb is too high.");
            foreach (double y in new[] { Street1Y, Street2Y })
                Check(Math.Min(y, SizeY - y) - half >= 8, "The lots beside the street are less than 8 m deep.");
            Check(MinHeight <= MaxHeight, "MinHeight is above MaxHeight.");
            Check(MinHeight <= MaxSlenderness * 8, "MaxSlenderness does not allow the lowest building.");
            Check(FloorHeight >= 2.5 && MinHeight >= 4 * FloorHeight, "The floors do not fit.");
            Check(LotWidth >= 8, "The lots are narrower than 8 m.");
            Check(BlockLength >= Math.Max(LandmarkWidth + LotWidth, SiteWidth + 2 * LotWidth), "The blocks are too short for hub, clinic or site.");

            // pads lie on the deep side: hub north of street 1, clinic south of street 2
            Check(SizeY - Street1Y - half >= PodiumDepth + 8 && Street2Y - half >= PodiumDepth + 8, "No room for the towers behind hub and clinic.");
            Check(PadSize + 2 <= Math.Min(PodiumDepth, LandmarkWidth), "The pad does not fit on the roof.");
            Check(Math.Max(HubRoof, ClinicRoof) < Math.Min(CorridorTo, MinHeight), "The pads are above the corridor.");

            Check(CorridorFrom < CorridorTo, "The corridor has no height.");
            double beside = half - CorridorWidth / 2;
            Check(beside > Math.Max(BalconyDepth, TerraceDepth), "A balcony reaches into the corridor.");
            Check(TerraceHeight + 2 <= MinHeight, "The terrace is above the roof.");
            Check(LampHeight < CorridorFrom, "The lamp posts reach into the corridor.");
            Check(CraneArmHeight >= CorridorFrom + 4, "The drone cannot pass below the crane arm.");
            Check(CraneArmGap < beside, "The crane arm does not reach across the corridor.");
            Check(Street2Y - half >= 20 && SiteWidth >= 12, "The construction site is too small for the crane.");
            Check(LampSpacing >= 5, "LampSpacing must be at least 5 m.");
            return e;
        }
    }
}
