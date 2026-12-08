using System;

namespace PolyDistrict.Geometry
{
    /// <summary>
    /// Immutable custom polygon zone record with district category, infill color, customizable outline,
    /// triangulated geometry, and interior label anchor.
    /// </summary>
    public sealed class CustomZoneData
    {
        public const float DefaultOutlineThickness = 3.0f;
        public const float DefaultOutlineDash = 0.0f;

        public readonly int Id;
        public readonly string Name;
        public readonly CustomDistrictType DistrictType;
        public readonly Polygon2D Polygon;
        public readonly Triangle2D[] Triangles;
        public readonly Vec2 LabelAnchor;

        // Infill RGBA
        public readonly byte R;
        public readonly byte G;
        public readonly byte B;
        public readonly byte A;
        public readonly bool Visible;

        // Outline settings
        public readonly bool ShowOutline;
        public readonly byte OutlineR;
        public readonly byte OutlineG;
        public readonly byte OutlineB;
        public readonly byte OutlineA;
        public readonly float OutlineThickness;
        public readonly float OutlineDash;

        // Zone policies
        public readonly PolicySet Policies;

        public CustomZoneData(
            int id,
            string name,
            Polygon2D polygon,
            byte r,
            byte g,
            byte b,
            byte a,
            bool visible = true,
            CustomDistrictType districtType = CustomDistrictType.SuburbsNeighbourhoods,
            bool showOutline = true,
            byte? outlineR = null,
            byte? outlineG = null,
            byte? outlineB = null,
            byte outlineA = 235,
            float outlineThickness = DefaultOutlineThickness,
            float outlineDash = DefaultOutlineDash,
            PolicySet policies = default(PolicySet))
            : this(
                id,
                name,
                districtType,
                polygon,
                PolygonTriangulator.Triangulate(polygon),
                Polygon2D.ComputeLabelAnchor(
                    polygon.MinX, polygon.MinZ, polygon.MaxX, polygon.MaxZ,
                    polygon.Contains,
                    polygon.SignedDistance),
                r, g, b, a, visible,
                showOutline,
                outlineR ?? BrightenChannel(r),
                outlineG ?? BrightenChannel(g),
                outlineB ?? BrightenChannel(b),
                outlineA,
                ClampThickness(outlineThickness),
                ClampDash(outlineDash),
                policies)
        {
        }

        private CustomZoneData(
            int id,
            string name,
            CustomDistrictType districtType,
            Polygon2D polygon,
            Triangle2D[] triangles,
            Vec2 labelAnchor,
            byte r,
            byte g,
            byte b,
            byte a,
            bool visible,
            bool showOutline,
            byte outlineR,
            byte outlineG,
            byte outlineB,
            byte outlineA,
            float outlineThickness,
            float outlineDash,
            PolicySet policies)
        {
            Id = id;
            DistrictType = districtType;
            Name = name ?? (CustomDistrictTypeInfo.GetDefaultNamePrefix(districtType) + " " + id);
            Polygon = polygon ?? throw new ArgumentNullException(nameof(polygon));
            Triangles = triangles;
            LabelAnchor = labelAnchor;
            R = r;
            G = g;
            B = b;
            A = a;
            Visible = visible;
            ShowOutline = showOutline;
            OutlineR = outlineR;
            OutlineG = outlineG;
            OutlineB = outlineB;
            OutlineA = outlineA;
            OutlineThickness = outlineThickness;
            OutlineDash = outlineDash;
            Policies = policies;
        }

        public CustomZoneData WithPolygon(Polygon2D newPolygon)
        {
            return new CustomZoneData(
                Id, Name, newPolygon, R, G, B, A, Visible, DistrictType,
                ShowOutline, OutlineR, OutlineG, OutlineB, OutlineA, OutlineThickness, OutlineDash, Policies);
        }

        public CustomZoneData WithColor(byte r, byte g, byte b, byte a)
        {
            return new CustomZoneData(
                Id, Name, DistrictType, Polygon, Triangles, LabelAnchor, r, g, b, a, Visible,
                ShowOutline, OutlineR, OutlineG, OutlineB, OutlineA, OutlineThickness, OutlineDash, Policies);
        }

        public CustomZoneData WithOutline(bool showOutline, byte outlineR, byte outlineG, byte outlineB, byte outlineA, float thickness, float dash)
        {
            return new CustomZoneData(
                Id, Name, DistrictType, Polygon, Triangles, LabelAnchor, R, G, B, A, Visible,
                showOutline, outlineR, outlineG, outlineB, outlineA, ClampThickness(thickness), ClampDash(dash), Policies);
        }

        public CustomZoneData WithName(string newName)
        {
            string safe = string.IsNullOrEmpty(newName)
                ? (CustomDistrictTypeInfo.GetDefaultNamePrefix(DistrictType) + " " + Id)
                : newName.Trim();
            return new CustomZoneData(
                Id, safe, DistrictType, Polygon, Triangles, LabelAnchor, R, G, B, A, Visible,
                ShowOutline, OutlineR, OutlineG, OutlineB, OutlineA, OutlineThickness, OutlineDash, Policies);
        }

        public CustomZoneData WithDistrictType(CustomDistrictType newType)
        {
            return new CustomZoneData(
                Id, Name, newType, Polygon, Triangles, LabelAnchor, R, G, B, A, Visible,
                ShowOutline, OutlineR, OutlineG, OutlineB, OutlineA, OutlineThickness, OutlineDash, Policies);
        }

        public CustomZoneData WithPolicies(PolicySet newPolicies)
        {
            return new CustomZoneData(
                Id, Name, DistrictType, Polygon, Triangles, LabelAnchor, R, G, B, A, Visible,
                ShowOutline, OutlineR, OutlineG, OutlineB, OutlineA, OutlineThickness, OutlineDash, newPolicies);
        }

        public static byte BrightenChannel(byte c)
        {
            int v = c + 45;
            return (byte)(v > 255 ? 255 : v);
        }

        public static float ClampThickness(float t)
        {
            if (float.IsNaN(t) || float.IsInfinity(t)) return DefaultOutlineThickness;
            if (t < 0.5f) return 0.5f;
            if (t > 16f) return 16f;
            return t;
        }

        public static float ClampDash(float d)
        {
            if (float.IsNaN(d) || float.IsInfinity(d)) return 0f;
            if (d < 0f) return 0f;
            if (d > 48f) return 48f;
            return d;
        }
    }
}
