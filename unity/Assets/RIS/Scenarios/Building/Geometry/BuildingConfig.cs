using System;
using System.Collections.Generic;
using UnityEngine;

namespace RIS.Scenarios.Building
{
    /// <summary>Parameters of the two-level logistics hub.</summary>
    [CreateAssetMenu(menuName = "RIS/Building config", fileName = "BuildingConfig")]
    public sealed class BuildingConfig : ScriptableObject
    {
        [Header("Envelope")]
        [Tooltip("Clear inner size east-west.")] public double SizeX = 60;
        [Tooltip("Clear inner size north-south.")] public double SizeY = 40;
        [Tooltip("Mezzanine floor level above the ground floor.")] public double GroundHeight = 8;
        [Tooltip("Clear height of the mezzanine.")] public double MezzanineHeight = 4;
        public double SlabThickness = 0.3;
        public double WallThickness = 0.3;
        public double PartitionThickness = 0.2;

        [Header("Atrium (centred, open over both levels)")]
        public double AtriumX = 20;
        public double AtriumY = 20;
        public double RailHeight = 1.1;

        [Header("Columns")]
        public double ColumnSpacing = 10;
        public double ColumnSize = 0.5;

        [Header("High-bay storage (west of the atrium)")]
        public double AisleWidth = 3;
        public double RackHeight = 7;
        public double RackDepth = 1.2;
        public int RackLevels = 5;
        public double BayWidth = 3;
        [Range(0, 1)] public double RackFill = 0.85;
        [Tooltip("Distance between sprinklers along an aisle.")] public double SprinklerSpacing = 6;

        [Header("Mezzanine offices (east of the atrium)")]
        public double CorridorWidth = 2.5;
        public double CorridorCentreX = 51.75;
        public double CorridorWallThickness = 0.15;
        [Tooltip("Walkway between the atrium rail and the offices.")] public double WalkwayWidth = 3.5;
        [Tooltip("Open passage north and south of the offices.")] public double EndPassage = 6;
        public int OfficesPerRow = 4;

        [Header("Stairwell (north-east corner)")]
        public double StairWidth = 3;
        public double StairLength = 7.2;

        [Header("Roller doors")]
        [Tooltip("Doors in the south wall of the loading dock.")] public int DockDoors = 3;
        public double DoorWidth = 4;
        public double DoorHeight = 4.5;
        [Tooltip("Centre of the door dock - storage.")] public double StorageDoorX = 14.5;
        [Tooltip("Centre of the door dock - atrium.")] public double AtriumDoorX = 34.5;

        [Header("Random (loads in the racks, pallets)")]
        public long Seed = 1;

        // ---- derived ----
        public double TotalHeight => GroundHeight + MezzanineHeight;
        /// <summary>Underside of the mezzanine slab.</summary>
        public double GroundClearHeight => GroundHeight - SlabThickness;
        public double AtriumX0 => (SizeX - AtriumX) / 2;
        public double AtriumX1 => AtriumX0 + AtriumX;
        public double AtriumY0 => (SizeY - AtriumY) / 2;
        public double AtriumY1 => AtriumY0 + AtriumY;
        /// <summary>The loading dock is the strip south of the atrium.</summary>
        public double DockDepth => AtriumY0;

        /// <summary>Raised when a value changes in the inspector.</summary>
        public event Action Changed;

        private void OnValidate() => Changed?.Invoke();

        /// <summary>Problems that make the building impossible (empty = valid).</summary>
        public List<string> Validate()
        {
            var e = new List<string>();
            void Check(bool ok, string msg) { if (!ok) e.Add(msg); }
            foreach (double v in new[] { SizeX, SizeY, GroundHeight, MezzanineHeight, SlabThickness, WallThickness, PartitionThickness,
                AtriumX, AtriumY, RailHeight, ColumnSpacing, ColumnSize, AisleWidth, RackHeight, RackDepth, BayWidth, SprinklerSpacing,
                CorridorWidth, CorridorWallThickness, WalkwayWidth, EndPassage, StairWidth, StairLength, DoorWidth, DoorHeight })
                if (!(v > 0) || double.IsInfinity(v)) { e.Add("All lengths must be positive."); return e; }

            Check(RackLevels >= 1 && OfficesPerRow >= 1 && DockDoors >= 0, "Counts must be at least 1 (dock doors 0).");
            Check(RackFill >= 0 && RackFill <= 1, "RackFill must be in 0..1.");
            Check(ColumnSpacing >= 2, "ColumnSpacing must be at least 2 m.");
            Check(SlabThickness < GroundHeight && RackHeight <= GroundClearHeight, "The racks do not fit under the mezzanine slab.");
            Check(DoorHeight < GroundClearHeight, "The doors are higher than the ground floor.");
            Check(AtriumX0 >= 2 * RackDepth + AisleWidth, "No room for an aisle west of the atrium.");
            Check(SizeY - DockDepth - 2 * AisleWidth >= BayWidth, "The racks have no length.");
            Check(DockDepth > AisleWidth, "The loading dock is too shallow.");

            double officeX0 = AtriumX1 + WalkwayWidth, half = CorridorWidth / 2 + CorridorWallThickness;
            Check(CorridorCentreX - half > officeX0 + 1 && CorridorCentreX + half < SizeX - 1, "The corridor does not fit between the offices.");
            Check(SizeY - 2 * EndPassage > OfficesPerRow * 1.5, "The offices are too narrow.");
            for (double x = ColumnSpacing; x < SizeX - 1e-6; x += ColumnSpacing)
                Check(Math.Abs(x - CorridorCentreX) >= (CorridorWidth + ColumnSize) / 2, $"The columns at x = {x:F1} stand in the corridor.");
            Check(StairLength < SizeX - AtriumX1 - WalkwayWidth && StairWidth < EndPassage, "The stairwell does not fit beside the offices.");

            double h = (DoorWidth + PartitionThickness) / 2;
            Check(StorageDoorX - h > 0 && StorageDoorX + h < AtriumX0, "The storage door is not in the storage wall.");
            Check(AtriumDoorX - h > AtriumX0 && AtriumDoorX + h < AtriumX1, "The atrium door is not in the atrium wall.");
            for (double x = ColumnSpacing; x < SizeX - 1e-6; x += ColumnSpacing)
                foreach (double d in new[] { StorageDoorX, AtriumDoorX })
                    Check(Math.Abs(x - d) >= (DoorWidth + ColumnSize) / 2, $"A column stands in the door at x = {d:F1}.");
            Check(DockDoors * (DoorWidth + 0.5) <= AtriumX1, "Too many dock doors.");
            return e;
        }
    }
}
