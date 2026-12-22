using LaoWu.Core;
using UnityEngine;

namespace LaoWu.Game
{
    /// <summary>
    /// Static block world for the 88x52 "魔幻老吴镇":
    /// 云顶猫山 (NW), 魔法高塔街 (NE), 老吴夜市 (E), 哈基米奇幻公园 (W),
    /// 月影码头 (S), 老吴广场 + 住宅街 (center), ring road 56x28.
    /// </summary>
    public static class World3D
    {
        private static readonly Color Sidewalk = new Color(0.58f, 0.56f, 0.52f);
        private static readonly Color Asphalt = new Color(0.24f, 0.255f, 0.29f);
        private static readonly Color LaneMark = new Color(0.88f, 0.84f, 0.62f);
        private static readonly Color Crosswalk = new Color(0.9f, 0.9f, 0.86f);
        private static readonly Color WarmGlow = new Color(1f, 0.88f, 0.52f);
        private static readonly Color CyanGlow = new Color(0.55f, 0.92f, 1f);
        private static readonly Color MagentaGlow = new Color(1f, 0.58f, 0.88f);
        private static readonly Color WoodDark = new Color(0.42f, 0.3f, 0.2f);

        public static Transform[] Build(Transform parent)
        {
            BlockKit.Init();
            var root = new GameObject("StaticWorld3D").transform;
            root.SetParent(parent, false);
            var buildingRoots = new Transform[Arena.Buildings.Length];

            BuildGround(root);
            BuildRoads(root);
            BuildZones(root);
            BuildMountainRange(root);
            for (int i = 0; i < Arena.Buildings.Length; i++)
            {
                RectA b = Arena.Buildings[i];
                if (i < 6) BuildTower(root, i, b);
                else if (i < 14) BuildHarborHouse(root, i, b);
                else if (i == 14) BuildGazebo(root, b);
                else if (i < 17) BuildInn(root, i, b);
                else BuildTownHouse(root, i, b);
                if (root.childCount > 0) buildingRoots[i] = root.GetChild(root.childCount - 1);
            }
            BuildDock(root);
            BuildParkDressing(root);
            BuildMarketLights(root);
            BuildPlaza(root);
            BuildLamps(root);
            BuildFence(root);
            return buildingRoots;
        }

        // ------------------------------------------------------------------ helpers

        private static Transform Node(Transform parent, string name, float x, float z)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = new Vector3(x, 0f, z);
            return t;
        }

        private static void Box(Transform t, Color c, float x, float y, float z, float sx, float sy, float sz, float rx = 0f, float ry = 0f, float rz = 0f)
        {
            BlockKit.Part(t, "b", BlockKit.UnitBox, c, new Vector3(x, y, z), new Vector3(rx, ry, rz), new Vector3(sx, sy, sz));
        }

        private static void Cyl(Transform t, Color c, float x, float y, float z, float d, float h)
        {
            BlockKit.Part(t, "c", BlockKit.Cylinder, c, new Vector3(x, y, z), Vector3.zero, new Vector3(d, h, d));
        }

        private static void Wire(Transform t, Vector3 a, Vector3 b, Color c, float thick)
        {
            Vector3 dir = b - a;
            float len = dir.magnitude;
            if (len < 0.001f) return;
            Vector3 mid = (a + b) * 0.5f;
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Asin(Mathf.Clamp(dir.y / len, -1f, 1f)) * Mathf.Rad2Deg;
            BlockKit.Part(t, "wire", BlockKit.UnitBox, c, mid, new Vector3(pitch, yaw, 0f), new Vector3(thick, thick, len));
        }

        // ------------------------------------------------------------------ ground

        private static void BuildGround(Transform root)
        {
            BlockKit.Part(root, "Base", BlockKit.UnitBox, new Color(0.1f, 0.13f, 0.15f), new Vector3(0f, -0.32f, 0f), Vector3.zero, new Vector3(108f, 0.2f, 72f));
            BlockKit.Part(root, "Land", BlockKit.UnitBox, new Color(0.24f, 0.34f, 0.23f), new Vector3(0f, -0.24f, 0f), Vector3.zero, new Vector3(96f, 0.2f, 60f));
            BlockKit.Part(root, "Grass", BlockKit.UnitBox, new Color(0.36f, 0.54f, 0.3f), new Vector3(0f, -0.11f, 0f), Vector3.zero, new Vector3(88f, 0.22f, 52f));

            // 月影码头 water strip just outside the south edge of the arena.
            BlockKit.Part(root, "Water", BlockKit.UnitBox, new Color(0.1f, 0.3f, 0.42f), new Vector3(0f, -0.17f, -30.2f), Vector3.zero, new Vector3(104f, 0.08f, 10f));
            Color[] streak = { new Color(0.2f, 0.42f, 0.55f), new Color(0.16f, 0.36f, 0.5f), new Color(0.28f, 0.5f, 0.6f) };
            float[] sxs = { -38f, -30f, -22f, -12f, -3f, 6f, 15f, 25f, 34f };
            for (int i = 0; i < sxs.Length; i++)
                BlockKit.Part(root, "Wave", BlockKit.UnitBox, streak[i % streak.Length], new Vector3(sxs[i], -0.125f, -27.0f - (i % 3) * 1.15f), Vector3.zero, new Vector3(2.4f + (i % 2) * 1.2f, 0.012f, 0.16f));
        }

        // ------------------------------------------------------------------ roads

        private static void BuildRoads(Transform root)
        {
            float w = Arena.LoopHalfW;
            float h = Arena.LoopHalfH;
            float sw = 4.8f;

            BlockKit.Part(root, "SideTop", BlockKit.UnitBox, Sidewalk, new Vector3(0f, 0.02f, h), Vector3.zero, new Vector3(2f * w + sw, 0.06f, sw));
            BlockKit.Part(root, "SideBottom", BlockKit.UnitBox, Sidewalk, new Vector3(0f, 0.02f, -h), Vector3.zero, new Vector3(2f * w + sw, 0.06f, sw));
            BlockKit.Part(root, "SideLeft", BlockKit.UnitBox, Sidewalk, new Vector3(-w, 0.02f, 0f), Vector3.zero, new Vector3(sw, 0.06f, 2f * h + sw));
            BlockKit.Part(root, "SideRight", BlockKit.UnitBox, Sidewalk, new Vector3(w, 0.02f, 0f), Vector3.zero, new Vector3(sw, 0.06f, 2f * h + sw));

            BlockKit.Part(root, "RoadTop", BlockKit.UnitBox, Asphalt, new Vector3(0f, 0.05f, h), Vector3.zero, new Vector3(2f * w + 3.0f, 0.08f, 3.0f));
            BlockKit.Part(root, "RoadBottom", BlockKit.UnitBox, Asphalt, new Vector3(0f, 0.05f, -h), Vector3.zero, new Vector3(2f * w + 3.0f, 0.08f, 3.0f));
            BlockKit.Part(root, "RoadLeft", BlockKit.UnitBox, Asphalt, new Vector3(-w, 0.05f, 0f), Vector3.zero, new Vector3(3.0f, 0.08f, 2f * h + 3.0f));
            BlockKit.Part(root, "RoadRight", BlockKit.UnitBox, Asphalt, new Vector3(w, 0.05f, 0f), Vector3.zero, new Vector3(3.0f, 0.08f, 2f * h + 3.0f));

            for (float x = -w + 2.2f; x <= w - 2.2f; x += 3.4f)
            {
                if (Mathf.Abs(x + 6f) < 1.6f || Mathf.Abs(x - 6f) < 1.6f) continue;
                BlockKit.Part(root, "DashT", BlockKit.UnitBox, LaneMark, new Vector3(x, 0.098f, h), Vector3.zero, new Vector3(1.2f, 0.012f, 0.14f));
                BlockKit.Part(root, "DashB", BlockKit.UnitBox, LaneMark, new Vector3(x, 0.098f, -h), Vector3.zero, new Vector3(1.2f, 0.012f, 0.14f));
            }
            for (float z = -h + 2.2f; z <= h - 2.2f; z += 3.4f)
            {
                if (Mathf.Abs(z + 4f) < 1.6f || Mathf.Abs(z - 4f) < 1.6f || Mathf.Abs(z + 10.5f) < 1.6f || Mathf.Abs(z - 10.5f) < 1.6f) continue;
                BlockKit.Part(root, "DashL", BlockKit.UnitBox, LaneMark, new Vector3(-w, 0.098f, z), Vector3.zero, new Vector3(0.14f, 0.012f, 1.2f));
                BlockKit.Part(root, "DashR", BlockKit.UnitBox, LaneMark, new Vector3(w, 0.098f, z), Vector3.zero, new Vector3(0.14f, 0.012f, 1.2f));
            }

            BuildCrosswalk(root, new Vector3(-6f, 0.1f, h), true);
            BuildCrosswalk(root, new Vector3(6f, 0.1f, -h), true);
            BuildCrosswalk(root, new Vector3(-w, 0.1f, -4f), false);
            BuildCrosswalk(root, new Vector3(w, 0.1f, 4f), false);
            BuildCrosswalk(root, new Vector3(-w, 0.1f, 10.5f), false);
            BuildCrosswalk(root, new Vector3(w, 0.1f, -10.5f), false);
        }

        private static void BuildCrosswalk(Transform root, Vector3 center, bool acrossX)
        {
            for (int i = -2; i <= 2; i++)
            {
                Vector3 p = acrossX
                    ? new Vector3(center.x + i * 0.6f, center.y, center.z)
                    : new Vector3(center.x, center.y, center.z + i * 0.6f);
                Vector3 s = acrossX ? new Vector3(0.34f, 0.012f, 2.5f) : new Vector3(2.5f, 0.012f, 0.34f);
                BlockKit.Part(root, "Cross", BlockKit.UnitBox, Crosswalk, p, Vector3.zero, s);
            }
        }

        // ------------------------------------------------------------------ themed ground zones

        private static void BuildZones(Transform root)
        {
            // 哈基米奇幻公园 meadow (west)
            BlockKit.Part(root, "ParkMeadow", BlockKit.Disc, new Color(0.28f, 0.5f, 0.27f), new Vector3(-36.3f, 0.012f, 0.5f), Vector3.zero, new Vector3(15.2f, 1f, 23f));
            // 云顶猫山 gravel apron (north-west)
            BlockKit.Part(root, "MountainApron", BlockKit.UnitBox, new Color(0.4f, 0.42f, 0.45f), new Vector3(-26.2f, 0.012f, 21.2f), Vector3.zero, new Vector3(34.5f, 0.03f, 9.2f));
            // 老吴夜市 slab (east)
            BlockKit.Part(root, "MarketSlab", BlockKit.UnitBox, new Color(0.55f, 0.47f, 0.42f), new Vector3(37.6f, 0.014f, 0f), Vector3.zero, new Vector3(11.6f, 0.035f, 18.2f));
            for (int k = -3; k <= 3; k++)
                BlockKit.Part(root, "MarketSeam", BlockKit.UnitBox, new Color(0.47f, 0.39f, 0.35f), new Vector3(37.6f, 0.034f, k * 2.4f), Vector3.zero, new Vector3(11.6f, 0.012f, 0.08f));
            // 月影码头 quay apron (south of the south row)
            BlockKit.Part(root, "Quay", BlockKit.UnitBox, new Color(0.52f, 0.5f, 0.46f), new Vector3(0f, 0.012f, -21.5f), Vector3.zero, new Vector3(86f, 0.03f, 6.2f));
            // 老吴广场 + avenues (center town)
            BlockKit.Part(root, "TownSlab", BlockKit.UnitBox, new Color(0.64f, 0.6f, 0.55f), new Vector3(0f, 0.014f, 0f), Vector3.zero, new Vector3(59f, 0.03f, 12.6f));
            BlockKit.Part(root, "AveNorth", BlockKit.UnitBox, new Color(0.6f, 0.57f, 0.53f), new Vector3(0f, 0.015f, 9.0f), Vector3.zero, new Vector3(4.6f, 0.03f, 5.4f));
            BlockKit.Part(root, "AveSouth", BlockKit.UnitBox, new Color(0.6f, 0.57f, 0.53f), new Vector3(0f, 0.015f, -9.0f), Vector3.zero, new Vector3(4.6f, 0.03f, 5.4f));
        }

        // ------------------------------------------------------------------ 云顶猫山

        private static void BuildMountainRange(Transform root)
        {
            float[] heightScale = { 1.16f, 0.92f, 1.06f, 0.84f };
            for (int i = 0; i < Arena.Mountains.Length; i++)
            {
                RectA r = Arena.Mountains[i];
                float s = heightScale[i % heightScale.Length];
                var t = Node(root, "Mountain" + i, r.X, r.Y);
                var rock = new Color(0.47f + i * 0.015f, 0.45f + i * 0.012f, 0.52f + i * 0.012f);
                var rockLight = Color.Lerp(rock, new Color(0.72f, 0.72f, 0.8f), 0.45f);
                float h1 = 1.7f * s, h2 = 1.5f * s, h3 = 1.2f * s;
                // tier 1
                Box(t, rock, 0f, h1 * 0.5f, 0f, r.W, h1, r.H);
                // tier 2 inset
                float w2 = r.W * 0.72f, d2 = r.H * 0.72f;
                Box(t, Color.Lerp(rock, rockLight, 0.35f), 0f, h1 + h2 * 0.5f, 0f, w2, h2, d2);
                // tier 3
                float w3 = r.W * 0.46f, d3 = r.H * 0.46f;
                float top3 = h1 + h2 + h3;
                Box(t, rockLight, 0f, h1 + h2 + h3 * 0.5f, 0f, w3, h3, d3);
                // snow cap + ice peak
                Box(t, new Color(0.9f, 0.94f, 1f), 0f, top3 + 0.11f, 0f, w3 + 0.12f, 0.22f, d3 + 0.12f);
                BlockKit.Part(t, "IcePeak", BlockKit.Pyramid, new Color(0.86f, 0.93f, 1f), new Vector3(0f, top3 + 0.2f, 0f), new Vector3(0f, i * 22f, 0f), new Vector3(w3 * 0.8f, 1.05f * s, d3 * 0.8f));
                // rock ledges on the south face
                Box(t, new Color(0.38f, 0.37f, 0.44f), -r.W * 0.28f, 0.3f, -r.H * 0.5f - 0.22f, r.W * 0.3f, 0.6f, 0.5f);
                Box(t, new Color(0.42f, 0.4f, 0.48f), r.W * 0.24f, 0.24f, -r.H * 0.5f - 0.18f, r.W * 0.26f, 0.48f, 0.42f);
                // magic crystals
                Color[] crystalCols = { new Color(0.4f, 0.92f, 1f), new Color(0.76f, 0.52f, 1f), new Color(1f, 0.6f, 0.9f) };
                Box(t, crystalCols[i % 3], r.W * 0.18f, top3 + 0.75f * s, -d3 * 0.1f, 0.24f, 1.1f * s, 0.24f, 0f, 20f, 24f);
                Box(t, crystalCols[(i + 1) % 3], -r.W * 0.14f, h1 + h2 + 0.35f, -d2 * 0.42f, 0.18f, 0.8f, 0.18f, 12f, -15f, -20f);
            }
            // glowing rune stones framing the 1.6m mountain pass (x ~ -22.7)
            BlockKit.Part(root, "PassRuneW", BlockKit.UnitBox, new Color(0.55f, 0.9f, 1f), new Vector3(-23.05f, 0.22f, 19.4f), new Vector3(0f, 14f, 12f), new Vector3(0.26f, 0.44f, 0.26f));
            BlockKit.Part(root, "PassRuneE", BlockKit.UnitBox, new Color(0.82f, 0.58f, 1f), new Vector3(-22.25f, 0.22f, 24.0f), new Vector3(0f, -10f, -12f), new Vector3(0.26f, 0.44f, 0.26f));
        }

        // ------------------------------------------------------------------ 魔法高塔街 towers (indices 0-5)

        private static void BuildTower(Transform root, int index, RectA b)
        {
            Transform t = Node(root, "Tower" + index, b.X, b.Y);
            float R = Mathf.Min(b.W, b.H) * 0.5f;
            float[] heights = { 4.3f, 3.7f, 4.8f, 3.5f, 4.5f, 3.9f };
            float hgt = heights[index % heights.Length];
            Color[] walls =
            {
                new Color(0.74f, 0.7f, 0.84f), new Color(0.62f, 0.76f, 0.8f), new Color(0.84f, 0.76f, 0.64f),
                new Color(0.6f, 0.58f, 0.8f), new Color(0.8f, 0.68f, 0.8f), new Color(0.68f, 0.78f, 0.68f)
            };
            Color[] roofs =
            {
                new Color(0.46f, 0.3f, 0.74f), new Color(0.2f, 0.56f, 0.64f), new Color(0.68f, 0.28f, 0.52f),
                new Color(0.3f, 0.34f, 0.74f), new Color(0.56f, 0.32f, 0.68f), new Color(0.22f, 0.52f, 0.52f)
            };
            Color wall = walls[index % walls.Length];
            Color roof = roofs[index % roofs.Length];
            Color dark = Color.Lerp(wall, new Color(0.28f, 0.28f, 0.36f), 0.45f);
            float roofH = 1.7f + (index % 3) * 0.3f;

            // body tiers
            Cyl(t, dark, 0f, 0.38f, 0f, R * 1.96f, 0.76f);
            Cyl(t, wall, 0f, 0.76f + (hgt - 0.76f) * 0.5f, 0f, R * 1.66f, hgt - 0.76f);
            Cyl(t, dark, 0f, hgt * 0.44f, 0f, R * 1.74f, 0.2f);
            Cyl(t, dark, 0f, hgt - 0.16f, 0f, R * 1.86f, 0.32f);

            // conical hat roof
            BlockKit.Part(t, "Roof", BlockKit.Pyramid, roof, new Vector3(0f, hgt, 0f), new Vector3(0f, index * 19f, 0f), new Vector3(R * 2.2f, roofH, R * 2.2f));
            Box(t, dark, 0f, hgt + roofH + 0.16f, 0f, 0.15f, 0.5f, 0.15f);
            Box(t, index % 2 == 0 ? CyanGlow : WarmGlow, 0f, hgt + roofH + 0.52f, 0f, 0.32f, 0.32f, 0.32f, 0f, 45f, 45f);

            // door + lintel + steps (south face)
            float zFront = -R * 0.83f;
            Box(t, new Color(0.32f, 0.22f, 0.16f), 0f, 0.86f, zFront - 0.04f, 0.74f, 1.32f, 0.16f);
            Box(t, dark, 0f, 1.58f, zFront - 0.05f, 0.98f, 0.16f, 0.26f);
            Box(t, new Color(0.62f, 0.6f, 0.58f), 0f, 0.13f, zFront - 0.34f, 1.1f, 0.26f, 0.42f);

            // glowing windows
            Color win = index % 3 == 0 ? WarmGlow : CyanGlow;
            float wy = hgt * 0.62f;
            Box(t, win, -R * 0.46f, wy, -R * 0.7f, 0.44f, 0.64f, 0.12f, 0f, 24f, 0f);
            Box(t, win, R * 0.46f, wy, -R * 0.7f, 0.44f, 0.64f, 0.12f, 0f, -24f, 0f);
            Box(t, win, 0f, Mathf.Min(hgt - 0.62f, 2.9f), -R * 0.84f, 0.4f, 0.5f, 0.12f);
            Box(t, dark, 0f, wy + 0.36f, -R * 0.71f, 1.9f, 0.08f, 0.1f);

            // hanging banner for variety
            if (index % 2 == 1)
            {
                Box(t, roof, -R * 0.38f, hgt * 0.34f, -R * 0.76f, 0.36f, 1.1f, 0.08f, 0f, 14f, 0f);
                Box(t, new Color(0.95f, 0.9f, 0.7f), -R * 0.38f, hgt * 0.34f, -R * 0.72f, 0.14f, 0.5f, 0.06f, 0f, 14f, 0f);
            }
        }

        // ------------------------------------------------------------------ 月影码头 harbor houses (indices 6-13)

        private static void BuildHarborHouse(Transform root, int index, RectA b)
        {
            Transform t = Node(root, "Harbor" + index, b.X, b.Y);
            float[] heights = { 2.3f, 2.0f, 2.4f, 2.1f, 2.2f, 2.0f, 2.4f, 2.1f };
            Color[] walls =
            {
                new Color(0.42f, 0.5f, 0.62f), new Color(0.72f, 0.52f, 0.42f), new Color(0.82f, 0.76f, 0.62f), new Color(0.4f, 0.58f, 0.58f),
                new Color(0.62f, 0.56f, 0.5f), new Color(0.74f, 0.6f, 0.56f), new Color(0.46f, 0.54f, 0.46f), new Color(0.66f, 0.62f, 0.72f)
            };
            Color[] roofs =
            {
                new Color(0.26f, 0.34f, 0.48f), new Color(0.56f, 0.28f, 0.24f), new Color(0.34f, 0.46f, 0.44f), new Color(0.3f, 0.4f, 0.5f),
                new Color(0.46f, 0.32f, 0.24f), new Color(0.5f, 0.3f, 0.34f), new Color(0.28f, 0.42f, 0.36f), new Color(0.36f, 0.3f, 0.5f)
            };
            int k = index - 6;
            float hgt = heights[k % heights.Length];
            Color wall = walls[k % walls.Length];
            Color roof = roofs[k % roofs.Length];

            Box(t, new Color(0.36f, 0.34f, 0.32f), 0f, 0.16f, 0f, b.W + 0.14f, 0.32f, b.H + 0.14f);
            Box(t, wall, 0f, hgt * 0.5f + 0.1f, 0f, b.W, hgt, b.H);
            Box(t, Color.Lerp(wall, Color.white, 0.25f), 0f, 1.25f, 0f, b.W + 0.06f, 0.12f, b.H + 0.06f);
            BuildGableRoof(t, b.W + 0.5f, b.H + 0.5f, 0.95f, roof, hgt + 0.1f);
            Box(t, Color.Lerp(roof, Color.black, 0.25f), 0f, hgt + 1.1f, 0f, b.W + 0.62f, 0.12f, 0.2f);

            float front = -b.H * 0.5f - 0.05f;
            // big warehouse door + small window
            Box(t, new Color(0.3f, 0.24f, 0.2f), -b.W * 0.2f, 0.86f, front, 1.4f, 1.3f, 0.12f);
            Box(t, new Color(0.82f, 0.78f, 0.7f), -b.W * 0.2f, 1.5f, front - 0.02f, 1.6f, 0.12f, 0.16f);
            for (int d = 0; d < 3; d++)
                Box(t, new Color(0.24f, 0.19f, 0.16f), -b.W * 0.2f - 0.45f + d * 0.45f, 0.86f, front - 0.05f, 0.06f, 1.2f, 0.04f);
            Box(t, (k % 2 == 0) ? WarmGlow : CyanGlow, b.W * 0.2f, hgt * 0.62f, front, 0.62f, 0.54f, 0.07f);
            Box(t, new Color(0.92f, 0.9f, 0.85f), b.W * 0.2f, hgt * 0.62f + 0.32f, front - 0.01f, 0.74f, 0.08f, 0.1f);
            if (b.W > 6.4f)
                Box(t, (k % 2 == 0) ? CyanGlow : WarmGlow, b.W * 0.34f, hgt * 0.62f, front, 0.52f, 0.5f, 0.07f);
            // barrel by the door
            Cyl(t, new Color(0.62f, 0.5f, 0.32f), b.W * 0.38f, 0.2f, front - 0.35f, 0.42f, 0.38f);
            if (k % 3 == 0)
                Box(t, new Color(0.85f, 0.78f, 0.62f), -b.W * 0.2f, 1.72f, front - 0.12f, 0.7f, 0.28f, 0.06f);
        }

        private static void BuildGableRoof(Transform t, float w, float d, float rise, Color c, float baseY)
        {
            float half = d * 0.5f;
            float len = Mathf.Sqrt(half * half + rise * rise) + 0.2f;
            float ang = Mathf.Atan2(rise, half) * Mathf.Rad2Deg;
            Color darker = Color.Lerp(c, Color.black, 0.18f);
            Box(t, darker, 0f, baseY + rise * 0.5f, -half * 0.5f, w, 0.15f, len, -ang, 0f, 0f);
            Box(t, c, 0f, baseY + rise * 0.5f, half * 0.5f, w, 0.15f, len, ang, 0f, 0f);
            // gable end walls
            Box(t, Color.Lerp(c, Color.white, 0.1f), -w * 0.5f + 0.08f, baseY + rise * 0.3f, 0f, 0.14f, rise * 0.55f, d * 0.55f);
            Box(t, Color.Lerp(c, Color.white, 0.1f), w * 0.5f - 0.08f, baseY + rise * 0.3f, 0f, 0.14f, rise * 0.55f, d * 0.55f);
        }

        // ------------------------------------------------------------------ 公园凉亭 gazebo (index 14)

        private static void BuildGazebo(Transform root, RectA b)
        {
            Transform t = Node(root, "Gazebo", b.X, b.Y);
            Color wood = new Color(0.62f, 0.48f, 0.34f);
            Color roof = new Color(0.28f, 0.52f, 0.55f);
            Color trim = new Color(0.86f, 0.78f, 0.56f);
            // floor
            Box(t, new Color(0.66f, 0.6f, 0.5f), 0f, 0.1f, 0f, b.W + 0.2f, 0.2f, b.H + 0.2f);
            Box(t, new Color(0.74f, 0.66f, 0.52f), 0f, 0.22f, 0f, b.W - 0.3f, 0.06f, b.H - 0.3f);
            // pillars around the rim
            float hx = b.W * 0.5f - 0.18f, hz = b.H * 0.5f - 0.18f;
            float[] px = { -hx, 0f, hx };
            for (int i = 0; i < 3; i++)
            {
                Box(t, wood, px[i], 1.25f, -hz, 0.26f, 2.1f, 0.26f);
                Box(t, wood, px[i], 1.25f, hz, 0.26f, 2.1f, 0.26f);
            }
            Box(t, wood, -hx, 1.25f, 0f, 0.26f, 2.1f, 0.26f);
            Box(t, wood, hx, 1.25f, 0f, 0.26f, 2.1f, 0.26f);
            // low railing (keeps the collision footprint readable)
            Box(t, trim, 0f, 0.56f, -hz, b.W - 0.4f, 0.14f, 0.1f);
            Box(t, trim, -hx, 0.56f, 0f, 0.1f, 0.14f, b.H - 0.4f);
            Box(t, trim, hx, 0.56f, 0f, 0.1f, 0.14f, b.H - 0.4f);
            Box(t, trim, 0f, 0.56f, hz, b.W - 0.4f, 0.14f, 0.1f);
            // eaves + pyramid roof
            Box(t, trim, 0f, 2.32f, 0f, b.W + 0.3f, 0.18f, b.H + 0.3f);
            BlockKit.Part(t, "Roof", BlockKit.Pyramid, roof, new Vector3(0f, 2.42f, 0f), new Vector3(0f, 0f, 0f), new Vector3(b.W + 0.9f, 1.7f, b.H + 0.7f));
            Box(t, trim, 0f, 4.2f, 0f, 0.16f, 0.42f, 0.16f);
            Box(t, MagentaGlow, 0f, 4.5f, 0f, 0.28f, 0.28f, 0.28f, 0f, 45f, 45f);
            // hanging lantern inside
            Box(t, WarmGlow, 0f, 1.85f, 0f, 0.3f, 0.36f, 0.3f);
            Box(t, new Color(0.3f, 0.3f, 0.32f), 0f, 2.16f, 0f, 0.06f, 0.3f, 0.06f);
        }

        // ------------------------------------------------------------------ 老吴夜市 inns (indices 15-16)

        private static void BuildInn(Transform root, int index, RectA b)
        {
            Transform t = Node(root, "Inn" + index, b.X, b.Y);
            Color wall = index == 15 ? new Color(0.82f, 0.7f, 0.54f) : new Color(0.76f, 0.6f, 0.5f);
            Color roof = index == 15 ? new Color(0.55f, 0.24f, 0.3f) : new Color(0.24f, 0.34f, 0.52f);
            Color wood = new Color(0.4f, 0.28f, 0.2f);
            float hgt = 3.1f;

            Box(t, wood, 0f, 0.16f, 0f, b.W + 0.16f, 0.32f, b.H + 0.16f);
            Box(t, wall, 0f, hgt * 0.5f + 0.1f, 0f, b.W, hgt, b.H);
            Box(t, Color.Lerp(wall, Color.white, 0.3f), 0f, 1.62f, 0f, b.W + 0.08f, 0.14f, b.H + 0.08f);
            BuildGableRoof(t, b.W + 0.7f, b.H + 0.7f, 1.3f, roof, hgt + 0.1f);
            Box(t, Color.Lerp(roof, Color.black, 0.3f), 0f, hgt + 1.45f, 0f, b.W + 0.85f, 0.15f, 0.24f);

            float front = -b.H * 0.5f - 0.05f;
            // ground-floor entrance + shop window
            Box(t, wood, -b.W * 0.24f, 0.95f, front, 1.05f, 1.5f, 0.14f);
            Box(t, WarmGlow, -b.W * 0.24f, 1.0f, front - 0.06f, 0.5f, 0.62f, 0.06f);
            Box(t, WarmGlow, b.W * 0.16f, 1.05f, front, 1.7f, 0.92f, 0.1f);
            Box(t, wood, b.W * 0.16f, 1.05f, front - 0.04f, 0.08f, 0.92f, 0.1f);
            Box(t, wood, b.W * 0.16f, 1.05f, front - 0.04f, 1.7f, 0.08f, 0.1f);
            // second-floor windows
            Box(t, WarmGlow, -b.W * 0.26f, 2.28f, front, 0.72f, 0.72f, 0.09f);
            Box(t, WarmGlow, b.W * 0.06f, 2.28f, front, 0.72f, 0.72f, 0.09f);
            Box(t, WarmGlow, b.W * 0.32f, 2.28f, front, 0.72f, 0.72f, 0.09f);
            // balcony slab + railing
            Box(t, wood, 0f, 1.86f, front - 0.3f, b.W * 0.86f, 0.1f, 0.6f);
            for (int k = 0; k < 7; k++)
                Box(t, Color.Lerp(wood, Color.white, 0.15f), -b.W * 0.4f + k * (b.W * 0.8f / 6f), 2.08f, front - 0.56f, 0.07f, 0.42f, 0.07f);
            Box(t, Color.Lerp(wood, Color.white, 0.15f), 0f, 2.3f, front - 0.56f, b.W * 0.84f, 0.08f, 0.1f);

            // neon signs
            Color neon = index == 15 ? MagentaGlow : CyanGlow;
            Color neon2 = index == 15 ? WarmGlow : MagentaGlow;
            Box(t, neon, b.W * 0.22f, hgt - 0.38f, front - 0.16f, 1.9f, 0.42f, 0.14f);
            Box(t, Color.white, b.W * 0.22f, hgt - 0.38f, front - 0.24f, 1.1f, 0.12f, 0.04f);
            Box(t, neon2, -b.W * 0.26f, hgt - 0.38f, front - 0.16f, 1.1f, 0.42f, 0.14f);
            Box(t, Color.white, -b.W * 0.26f, hgt - 0.38f, front - 0.24f, 0.6f, 0.12f, 0.04f);
            // glowing lanterns under the eave
            for (int k = 0; k < 4; k++)
            {
                float lx = -b.W * 0.36f + k * (b.W * 0.72f / 3f);
                Box(t, new Color(0.2f, 0.16f, 0.12f), lx, hgt - 0.06f, front - 0.72f, 0.05f, 0.22f, 0.05f);
                Box(t, k % 2 == 0 ? new Color(1f, 0.42f, 0.32f) : new Color(1f, 0.68f, 0.34f), lx, hgt - 0.3f, front - 0.72f, 0.26f, 0.3f, 0.26f);
                Box(t, new Color(1f, 0.85f, 0.5f), lx, hgt - 0.5f, front - 0.72f, 0.1f, 0.12f, 0.1f);
            }
        }

        // ------------------------------------------------------------------ 老吴广场/住宅街 town houses (indices 17-32)

        private static void BuildTownHouse(Transform root, int index, RectA b)
        {
            Transform t = Node(root, "House" + index, b.X, b.Y);
            Color[] walls =
            {
                new Color(0.8f, 0.7f, 0.58f), new Color(0.76f, 0.6f, 0.5f), new Color(0.7f, 0.74f, 0.8f), new Color(0.82f, 0.74f, 0.62f),
                new Color(0.66f, 0.62f, 0.56f), new Color(0.74f, 0.66f, 0.72f), new Color(0.68f, 0.74f, 0.64f), new Color(0.72f, 0.58f, 0.48f)
            };
            Color[] roofs =
            {
                new Color(0.72f, 0.32f, 0.26f), new Color(0.3f, 0.42f, 0.6f), new Color(0.24f, 0.5f, 0.48f), new Color(0.5f, 0.34f, 0.24f),
                new Color(0.44f, 0.36f, 0.6f), new Color(0.38f, 0.5f, 0.34f), new Color(0.62f, 0.32f, 0.38f)
            };
            float[] heights = { 2.3f, 2.6f, 2.2f, 2.5f, 2.4f, 2.8f, 2.3f, 2.6f };
            int k = index - 17;
            float hgt = heights[k % heights.Length];
            Color wall = walls[k % walls.Length];
            Color roof = roofs[k % roofs.Length];

            Box(t, Color.Lerp(wall, new Color(0.35f, 0.33f, 0.32f), 0.4f), 0f, 0.16f, 0f, b.W + 0.14f, 0.32f, b.H + 0.14f);
            Box(t, wall, 0f, hgt * 0.5f + 0.1f, 0f, b.W, hgt, b.H);
            Box(t, Color.Lerp(wall, Color.white, 0.25f), 0f, 1.18f, 0f, b.W + 0.06f, 0.1f, b.H + 0.06f);
            // hip roof
            BlockKit.Part(t, "Roof", BlockKit.Pyramid, roof, new Vector3(0f, hgt + 0.1f, 0f), new Vector3(0f, 0f, 0f), new Vector3(b.W + 0.52f, 1.18f, b.H + 0.52f));
            Box(t, Color.Lerp(roof, Color.black, 0.28f), 0f, hgt + 1.3f, 0f, b.W * 0.34f, 0.12f, b.H * 0.34f);
            if (k % 3 == 0)
            {
                Box(t, new Color(0.56f, 0.34f, 0.28f), b.W * 0.28f, hgt + 1.05f, b.H * 0.18f, 0.42f, 0.9f, 0.42f);
                Box(t, new Color(0.3f, 0.28f, 0.28f), b.W * 0.28f, hgt + 1.52f, b.H * 0.18f, 0.48f, 0.1f, 0.48f);
            }

            float front = -b.H * 0.5f - 0.05f;
            Color door = k % 3 == 0 ? new Color(0.3f, 0.24f, 0.18f) : (k % 3 == 1 ? new Color(0.24f, 0.38f, 0.5f) : new Color(0.52f, 0.28f, 0.24f));
            Box(t, door, -b.W * 0.2f, 0.76f, front, 0.76f, 1.12f, 0.12f);
            Box(t, Color.Lerp(wall, Color.white, 0.45f), -b.W * 0.2f, 1.38f, front - 0.02f, 0.98f, 0.12f, 0.2f);
            // striped awning
            Color awn = k % 2 == 0 ? new Color(0.82f, 0.32f, 0.28f) : new Color(0.26f, 0.48f, 0.72f);
            Color awnB = new Color(0.94f, 0.92f, 0.86f);
            for (int a = 0; a < 4; a++)
                Box(t, a % 2 == 0 ? awn : awnB, -b.W * 0.2f - 0.63f + a * 0.42f, 1.52f, front - 0.24f, 0.42f, 0.07f, 0.58f, -20f, 0f, 0f);
            // glowing windows
            Color glass = (k % 3 == 1) ? CyanGlow : new Color(1f, 0.9f, 0.58f);
            float wy = hgt * 0.64f;
            Box(t, glass, b.W * 0.1f, wy, front, 0.62f, 0.54f, 0.07f);
            Box(t, glass, b.W * 0.3f, wy, front, 0.62f, 0.54f, 0.07f);
            Box(t, new Color(0.94f, 0.92f, 0.88f), b.W * 0.1f, wy + 0.31f, front - 0.01f, 0.72f, 0.07f, 0.1f);
            Box(t, new Color(0.94f, 0.92f, 0.88f), b.W * 0.3f, wy + 0.31f, front - 0.01f, 0.72f, 0.07f, 0.1f);
            Box(t, new Color(0.94f, 0.92f, 0.88f), b.W * 0.2f, wy, front - 0.01f, 0.06f, 0.56f, 0.09f);
            // flower box on some
            if (k % 2 == 0)
            {
                Box(t, new Color(0.48f, 0.34f, 0.24f), b.W * 0.2f, wy - 0.38f, front - 0.12f, 1.28f, 0.16f, 0.24f);
                Color fc = k % 4 == 0 ? new Color(0.96f, 0.52f, 0.62f) : new Color(0.98f, 0.84f, 0.36f);
                for (int f = 0; f < 4; f++)
                    Box(t, f % 2 == 0 ? fc : new Color(0.36f, 0.64f, 0.34f), b.W * 0.2f - 0.48f + f * 0.32f, wy - 0.25f, front - 0.14f, 0.2f, 0.16f, 0.2f);
            }
            // shop sign on some
            if (k % 3 != 2)
            {
                Color signCol = k % 3 == 0 ? new Color(0.92f, 0.76f, 0.28f) : new Color(0.4f, 0.74f, 0.48f);
                Box(t, signCol, b.W * 0.05f, hgt - 0.22f, front - 0.16f, 1.5f, 0.34f, 0.12f);
                Box(t, new Color(0.97f, 0.95f, 0.9f), b.W * 0.05f, hgt - 0.22f, front - 0.23f, 0.85f, 0.1f, 0.04f);
            }
        }

        // ------------------------------------------------------------------ 月影码头 dock

        private static void BuildDock(Transform root)
        {
            // boardwalk planks along the south edge (z -26 .. -24.4)
            Color plank = new Color(0.52f, 0.4f, 0.28f);
            Color seam = new Color(0.4f, 0.3f, 0.2f);
            BlockKit.Part(root, "Boardwalk", BlockKit.UnitBox, plank, new Vector3(0f, 0.035f, -25.2f), Vector3.zero, new Vector3(88f, 0.07f, 1.6f));
            for (float x = -42f; x <= 42f; x += 1.4f)
                BlockKit.Part(root, "PlankSeam", BlockKit.UnitBox, seam, new Vector3(x, 0.075f, -25.2f), Vector3.zero, new Vector3(0.07f, 0.012f, 1.6f));
            // bollards just outside the play bounds
            Color iron = new Color(0.22f, 0.24f, 0.28f);
            for (float x = -41f; x <= 41f; x += 6.8f)
            {
                BlockKit.Part(root, "Bollard", BlockKit.Cylinder, iron, new Vector3(x, 0.3f, -25.95f), Vector3.zero, new Vector3(0.22f, 0.6f, 0.22f));
                BlockKit.Part(root, "BollardCap", BlockKit.Cylinder, new Color(0.82f, 0.72f, 0.4f), new Vector3(x, 0.63f, -25.95f), Vector3.zero, new Vector3(0.28f, 0.1f, 0.28f));
            }
            // boats floating on the water beyond the quay
            BuildBoat(root, -33.5f, -27.8f, 8f, new Color(0.56f, 0.3f, 0.24f), new Color(0.84f, 0.8f, 0.7f), new Color(0.95f, 0.72f, 0.3f));
            BuildBoat(root, -11f, -28.0f, -6f, new Color(0.24f, 0.42f, 0.56f), new Color(0.86f, 0.72f, 0.5f), new Color(0.85f, 0.36f, 0.32f));
            BuildBoat(root, 12f, -27.9f, 5f, new Color(0.3f, 0.48f, 0.4f), new Color(0.8f, 0.74f, 0.62f), new Color(0.5f, 0.8f, 0.9f));
            BuildBoat(root, 34f, -28.0f, -9f, new Color(0.6f, 0.44f, 0.26f), new Color(0.82f, 0.82f, 0.88f), new Color(0.9f, 0.5f, 0.7f));
            // a small dock crane at the south-east corner
            Transform c = Node(root, "Crane", 43.2f, -25.2f);
            Box(c, iron, 0f, 0.25f, 0f, 0.7f, 0.5f, 0.7f);
            Box(c, new Color(0.6f, 0.42f, 0.24f), 0f, 1.7f, 0f, 0.24f, 3.0f, 0.24f);
            Box(c, new Color(0.6f, 0.42f, 0.24f), -0.2f, 2.9f, -1.1f, 0.18f, 0.18f, 2.7f, 22f, 0f, 0f);
            Box(c, iron, 0f, 2.5f, -2.2f, 0.05f, 1.0f, 0.05f);
            Box(c, new Color(0.85f, 0.72f, 0.32f), 0f, 1.95f, -2.2f, 0.34f, 0.3f, 0.34f);
            // harbor lamp posts along the quay
            for (int i = 0; i < 5; i++)
                BuildLampAt(root, new Vector3(-30.5f + i * 14.2f, 0f, -18.2f), new Color(1f, 0.72f, 0.42f));
        }

        private static void BuildBoat(Transform root, float x, float z, float yaw, Color hull, Color cabin, Color flag)
        {
            Transform t = Node(root, "Boat", x, z);
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Box(t, hull, 0f, 0.06f, 0f, 2.7f, 0.4f, 1.0f);
            Box(t, Color.Lerp(hull, Color.black, 0.25f), 0f, 0.28f, 0f, 2.1f, 0.08f, 0.7f);
            Box(t, hull, -1.42f, 0.12f, 0f, 0.42f, 0.3f, 0.64f, 0f, 0f, 18f);
            Box(t, hull, 1.42f, 0.12f, 0f, 0.42f, 0.3f, 0.64f, 0f, 0f, -18f);
            Box(t, cabin, 0.35f, 0.52f, 0f, 0.78f, 0.55f, 0.7f);
            Box(t, new Color(0.2f, 0.26f, 0.34f), 0.35f, 0.58f, -0.36f, 0.42f, 0.26f, 0.04f);
            Box(t, WoodDark, -0.55f, 0.95f, 0f, 0.08f, 1.5f, 0.08f);
            Box(t, flag, -0.33f, 1.52f, 0f, 0.36f, 0.24f, 0.04f);
        }

        // ------------------------------------------------------------------ 哈基米奇幻公园

        private static void BuildParkDressing(Transform root)
        {
            // sand ring around the pond (pond prop sits at -37.6, 1.6 r 2.4)
            BlockKit.Part(root, "PondSand", BlockKit.Disc, new Color(0.68f, 0.6f, 0.44f), new Vector3(-37.6f, 0.024f, 1.6f), Vector3.zero, new Vector3(7.0f, 1f, 7.0f));
            // stepping stone path from the west gate toward the pond
            Color stoneA = new Color(0.64f, 0.6f, 0.52f);
            Vector2[] stones = { new Vector2(-30.8f, 1.4f), new Vector2(-31.9f, 1.7f), new Vector2(-33.1f, 1.3f), new Vector2(-34.2f, 1.8f) };
            for (int i = 0; i < stones.Length; i++)
                Box(root, i % 2 == 0 ? stoneA : new Color(0.72f, 0.68f, 0.58f), stones[i].x, 0.035f, stones[i].y, 0.85f, 0.05f, 0.62f, 0f, 12f * i, 0f);

            // flower patches
            Color[] flowers = { new Color(0.94f, 0.55f, 0.65f), new Color(0.96f, 0.85f, 0.35f), new Color(0.92f, 0.92f, 0.9f), new Color(0.7f, 0.6f, 0.98f) };
            Vector2[] spots =
            {
                new Vector2(-42.0f, 3.2f), new Vector2(-41.8f, 3.6f), new Vector2(-41.4f, 2.8f),
                new Vector2(-41.0f, 12.2f), new Vector2(-41.5f, 12.6f), new Vector2(-40.6f, 12.8f),
                new Vector2(-33.0f, 0.8f), new Vector2(-32.5f, 1.2f), new Vector2(-32.9f, 0.2f),
                new Vector2(-34.6f, -6.0f), new Vector2(-34.1f, -6.4f),
                new Vector2(-42.6f, -7.6f), new Vector2(-43.0f, -7.1f), new Vector2(-42.1f, -7.9f),
                new Vector2(-38.6f, -6.6f), new Vector2(-39.1f, -6.3f),
                new Vector2(-30.8f, -8.8f), new Vector2(-31.3f, -9.2f)
            };
            for (int i = 0; i < spots.Length; i++)
                Box(root, flowers[i % flowers.Length], spots[i].x, 0.08f, spots[i].y, 0.16f, 0.16f, 0.16f, 0f, i * 27f, 0f);

            // giant glowing mushrooms (fairy ring)
            BuildMushroom(root, -42.6f, 1.0f, new Color(0.55f, 0.9f, 1f), 1.25f);
            BuildMushroom(root, -41.4f, 11.6f, new Color(1f, 0.6f, 0.86f), 1.5f);
            BuildMushroom(root, -33.2f, 2.2f, new Color(0.76f, 0.62f, 1f), 1.05f);
            BuildMushroom(root, -37.8f, -6.8f, new Color(0.6f, 0.96f, 0.78f), 1.35f);
            BuildMushroom(root, -31.4f, -10.6f, new Color(1f, 0.8f, 0.5f), 1.1f);
            BuildMushroom(root, -43.0f, 5.8f, new Color(0.55f, 0.78f, 1f), 0.95f);

            // park glow posts
            BuildLampAt(root, new Vector3(-41.4f, 0f, -0.4f), new Color(0.6f, 0.95f, 1f));
            BuildLampAt(root, new Vector3(-34.0f, 0f, -0.4f), new Color(0.62f, 0.95f, 0.8f));
            BuildLampAt(root, new Vector3(-39.6f, 0f, 6.6f), new Color(1f, 0.68f, 0.86f));
        }

        private static void BuildMushroom(Transform root, float x, float z, Color cap, float scale)
        {
            Transform t = Node(root, "Mushroom", x, z);
            Cyl(t, new Color(0.86f, 0.82f, 0.72f), 0f, 0.35f * scale, 0f, 0.34f * scale, 0.7f * scale);
            BlockKit.Part(t, "Cap", BlockKit.Pyramid, cap, new Vector3(0f, 0.68f * scale, 0f), new Vector3(0f, x * 13f, 0f), new Vector3(1.25f * scale, 0.62f * scale, 1.25f * scale));
            Cyl(t, Color.Lerp(cap, Color.white, 0.35f), 0f, 0.72f * scale, 0f, 1.12f * scale, 0.12f * scale);
            Box(t, Color.white, 0.3f * scale, 0.94f * scale, -0.28f * scale, 0.14f * scale, 0.1f * scale, 0.14f * scale);
            Box(t, Color.white, -0.32f * scale, 0.88f * scale, -0.2f * scale, 0.12f * scale, 0.1f * scale, 0.12f * scale);
        }

        // ------------------------------------------------------------------ 老吴夜市 lights

        private static void BuildMarketLights(Transform root)
        {
            // two strings of lanterns spanning the market alley
            Vector3[][] strings = new Vector3[2][];
            strings[0] = new[] { new Vector3(35.2f, 3.05f, 7.9f), new Vector3(35.2f, 2.45f, 0f), new Vector3(35.2f, 3.05f, -7.9f) };
            strings[1] = new[] { new Vector3(43.2f, 3.05f, 7.9f), new Vector3(43.2f, 2.5f, 0f), new Vector3(43.2f, 3.05f, -7.9f) };
            Color[] bulbCols = { new Color(1f, 0.4f, 0.34f), new Color(1f, 0.7f, 0.34f), new Color(0.5f, 0.9f, 1f), new Color(1f, 0.58f, 0.88f) };
            for (int s = 0; s < strings.Length; s++)
            {
                Vector3[] pts = strings[s];
                const int bulbs = 10;
                Vector3 prev = pts[0];
                for (int i = 1; i <= bulbs; i++)
                {
                    float u = i / (float)bulbs;
                    float tt = u * 2f;
                    Vector3 p = tt < 1f ? Vector3.Lerp(pts[0], pts[1], tt) : Vector3.Lerp(pts[1], pts[2], tt - 1f);
                    Wire(root, prev, p, new Color(0.16f, 0.14f, 0.13f), 0.035f);
                    prev = p;
                    if (i % 2 == 0)
                    {
                        Transform b = Node(root, "Lantern", p.x, p.z);
                        Box(b, new Color(0.2f, 0.16f, 0.12f), 0f, p.y - 0.08f, 0f, 0.04f, 0.14f, 0.04f);
                        Box(b, bulbCols[(s * 2 + i / 2) % bulbCols.Length], 0f, p.y - 0.26f, 0f, 0.26f, 0.3f, 0.26f, 0f, 45f, 0f);
                        Box(b, new Color(1f, 0.9f, 0.62f), 0f, p.y - 0.26f, 0f, 0.13f, 0.16f, 0.13f, 0f, 45f, 0f);
                    }
                }
            }
            // poles at both ends so the strings do not float
            float[] pz = { 7.9f, -7.9f };
            float[] px = { 35.2f, 43.2f };
            for (int a = 0; a < 2; a++)
            {
                for (int b = 0; b < 2; b++)
                {
                    Transform p = Node(root, "LanternPole", px[a], pz[b]);
                    Box(p, WoodDark, 0f, 1.55f, 0f, 0.16f, 3.1f, 0.16f);
                    Box(p, new Color(0.72f, 0.22f, 0.2f), 0f, 3.13f, 0f, 0.34f, 0.12f, 0.34f);
                }
            }
            // market crates
            Box(root, new Color(0.62f, 0.46f, 0.3f), 42.4f, 0.24f, 7.2f, 0.6f, 0.48f, 0.6f, 0f, 14f, 0f);
            Box(root, new Color(0.56f, 0.4f, 0.26f), 42.5f, 0.22f, 6.55f, 0.5f, 0.44f, 0.5f, 0f, -10f, 0f);
            Box(root, new Color(0.66f, 0.5f, 0.32f), 42.3f, 0.2f, -7.0f, 0.56f, 0.4f, 0.56f, 0f, 22f, 0f);
        }

        // ------------------------------------------------------------------ 老吴广场 mosaic

        private static void BuildPlaza(Transform root)
        {
            Color ringCol = new Color(0.8f, 0.74f, 0.62f);
            BlockKit.Part(root, "PlazaRing", BlockKit.Ring, ringCol, new Vector3(0f, 0.045f, 0f), Vector3.zero, new Vector3(8.6f, 1f, 8.6f));
            BlockKit.Part(root, "PlazaDisc", BlockKit.Disc, new Color(0.72f, 0.68f, 0.6f), new Vector3(0f, 0.04f, 0f), Vector3.zero, new Vector3(6.8f, 1f, 6.8f));
            // big golden fish mosaic (老吴的鱼)
            Color goldf = new Color(0.86f, 0.66f, 0.28f);
            Color goldD = new Color(0.66f, 0.48f, 0.2f);
            Box(root, goldf, -0.3f, 0.052f, 0f, 2.6f, 0.012f, 0.95f);
            Box(root, goldf, 0.9f, 0.052f, 0f, 0.7f, 0.012f, 0.62f);
            Box(root, goldD, 1.5f, 0.052f, 0.42f, 0.72f, 0.012f, 0.34f, 0f, 28f, 0f);
            Box(root, goldD, 1.5f, 0.052f, -0.42f, 0.72f, 0.012f, 0.34f, 0f, -28f, 0f);
            Box(root, new Color(0.26f, 0.3f, 0.4f), -1.05f, 0.056f, 0.16f, 0.2f, 0.012f, 0.2f);
            Box(root, goldD, -0.95f, 0.052f, 0f, 0.12f, 0.012f, 0.9f);
            Box(root, new Color(0.9f, 0.86f, 0.74f), 0.1f, 0.052f, 0.26f, 0.9f, 0.012f, 0.14f);
            Box(root, new Color(0.9f, 0.86f, 0.74f), 0.1f, 0.052f, -0.26f, 0.9f, 0.012f, 0.14f);
            // four corner planters with glowing flowers
            float[] sx = { -4.4f, 4.4f };
            float[] sz = { -4.0f, 4.0f };
            for (int a = 0; a < 2; a++)
            {
                for (int b = 0; b < 2; b++)
                {
                    Box(root, new Color(0.5f, 0.46f, 0.42f), sx[a], 0.16f, sz[b], 1.0f, 0.28f, 1.0f, 0f, 8f, 0f);
                    Box(root, new Color(0.32f, 0.56f, 0.32f), sx[a], 0.36f, sz[b], 0.8f, 0.16f, 0.8f, 0f, -6f, 0f);
                    Box(root, (a + b) % 2 == 0 ? new Color(1f, 0.64f, 0.78f) : new Color(0.66f, 0.92f, 1f), sx[a], 0.52f, sz[b], 0.3f, 0.22f, 0.3f, 0f, 30f, 0f);
                }
            }
        }

        // ------------------------------------------------------------------ lamps & fence

        private static void BuildLamps(Transform root)
        {
            Color warm = new Color(1f, 0.86f, 0.52f);
            Color teal = new Color(0.55f, 0.92f, 1f);
            // plaza avenue lamps
            BuildLampAt(root, new Vector3(-11.5f, 0f, 0f), teal);
            BuildLampAt(root, new Vector3(11.5f, 0f, 0f), teal);
            BuildLampAt(root, new Vector3(-22f, 0f, 0f), warm);
            BuildLampAt(root, new Vector3(22f, 0f, 0f), warm);
            // north sidewalk
            float[] nx = { -24f, -12f, 0f, 12f, 24f, 36f };
            for (int i = 0; i < nx.Length; i++) BuildLampAt(root, new Vector3(nx[i], 0f, 16.6f), warm);
            // south quay side
            float[] sx = { -30f, -18f, -6f, 6f, 18f, 30f };
            for (int i = 0; i < sx.Length; i++) BuildLampAt(root, new Vector3(sx[i], 0f, -17.0f), warm);
            // west park side
            float[] wz = { -13f, -5f, 3f, 11f };
            for (int i = 0; i < wz.Length; i++) BuildLampAt(root, new Vector3(-30.0f, 0f, wz[i]), i % 2 == 0 ? teal : warm);
            // east market side
            float[] ez = { -13f, -4.5f, 4.5f, 13f };
            for (int i = 0; i < ez.Length; i++) BuildLampAt(root, new Vector3(30.6f, 0f, ez[i]), i % 2 == 0 ? new Color(1f, 0.68f, 0.5f) : warm);
            // tower street lanterns
            float[] tx = { -8f, 0f, 8f, 17f, 26f, 35f };
            for (int i = 0; i < tx.Length; i++)
                BuildLampAt(root, new Vector3(tx[i], 0f, 18.3f), i % 2 == 0 ? teal : new Color(0.86f, 0.66f, 1f));
        }

        private static void BuildLampAt(Transform root, Vector3 pos, Color glow)
        {
            Transform t = Node(root, "Lamp", pos.x, pos.z);
            Color metal = new Color(0.24f, 0.26f, 0.3f);
            Box(t, metal, 0f, 0.12f, 0f, 0.32f, 0.24f, 0.32f);
            Cyl(t, metal, 0f, 1.3f, 0f, 0.14f, 2.4f);
            Box(t, glow, 0f, 2.56f, 0f, 0.36f, 0.26f, 0.36f);
            Box(t, metal, 0f, 2.74f, 0f, 0.44f, 0.08f, 0.44f);
            Box(t, metal, 0f, 2.38f, 0f, 0.42f, 0.06f, 0.42f);
        }

        private static void BuildFence(Transform root)
        {
            Color hedge = new Color(0.2f, 0.36f, 0.24f);
            Color post = new Color(0.42f, 0.38f, 0.34f);
            float hw = Arena.HalfW + 0.55f, hh = Arena.HalfH + 0.55f;
            BlockKit.Part(root, "FenceN", BlockKit.UnitBox, hedge, new Vector3(0f, 0.26f, hh), Vector3.zero, new Vector3(hw * 2f, 0.52f, 0.38f));
            BlockKit.Part(root, "FenceS", BlockKit.UnitBox, hedge, new Vector3(0f, 0.26f, -hh), Vector3.zero, new Vector3(hw * 2f, 0.52f, 0.38f));
            BlockKit.Part(root, "FenceW", BlockKit.UnitBox, hedge, new Vector3(-hw, 0.26f, 0f), Vector3.zero, new Vector3(0.38f, 0.52f, hh * 2f));
            BlockKit.Part(root, "FenceE", BlockKit.UnitBox, hedge, new Vector3(hw, 0.26f, 0f), Vector3.zero, new Vector3(0.38f, 0.52f, hh * 2f));
            for (float x = -40f; x <= 40f; x += 10f)
            {
                BlockKit.Part(root, "PostN", BlockKit.UnitBox, post, new Vector3(x, 0.36f, hh), Vector3.zero, new Vector3(0.6f, 0.72f, 0.6f));
                BlockKit.Part(root, "PostS", BlockKit.UnitBox, post, new Vector3(x, 0.36f, -hh), Vector3.zero, new Vector3(0.6f, 0.72f, 0.6f));
            }
            for (float z = -20f; z <= 20f; z += 10f)
            {
                BlockKit.Part(root, "PostW", BlockKit.UnitBox, post, new Vector3(-hw, 0.36f, z), Vector3.zero, new Vector3(0.6f, 0.72f, 0.6f));
                BlockKit.Part(root, "PostE", BlockKit.UnitBox, post, new Vector3(hw, 0.36f, z), Vector3.zero, new Vector3(0.6f, 0.72f, 0.6f));
            }
            BuildLampAt(root, new Vector3(-41.5f, 0f, 23.8f), new Color(0.55f, 0.92f, 1f));
            BuildLampAt(root, new Vector3(41.5f, 0f, 23.8f), new Color(0.86f, 0.66f, 1f));
            BuildLampAt(root, new Vector3(-41.5f, 0f, -23.6f), new Color(1f, 0.72f, 0.42f));
            BuildLampAt(root, new Vector3(41.5f, 0f, -23.6f), new Color(1f, 0.72f, 0.42f));
        }
    }
}
