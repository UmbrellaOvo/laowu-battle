using System;

namespace LaoWu.Core
{
    /// <summary>Axis-aligned rectangle in world space.</summary>
    public struct RectA
    {
        public float X, Y, W, H; // X,Y = center

        public RectA(float cx, float cy, float w, float h)
        {
            X = cx;
            Y = cy;
            W = w;
            H = h;
        }

        public float Left => X - W * 0.5f;
        public float Right => X + W * 0.5f;
        public float Bottom => Y - H * 0.5f;
        public float Top => Y + H * 0.5f;

        public bool Contains(Vec2 p)
        {
            return p.X >= Left && p.X <= Right && p.Y >= Bottom && p.Y <= Top;
        }

        public Vec2 ClosestPoint(Vec2 p)
        {
            float cx = p.X < Left ? Left : (p.X > Right ? Right : p.X);
            float cy = p.Y < Bottom ? Bottom : (p.Y > Top ? Top : p.Y);
            return new Vec2(cx, cy);
        }
    }

    /// <summary>
    /// "魔幻老吴镇" — 88 x 52 arena: ring road 56 x 28 (perimeter 168), 33 buildings, 4 mountain blocks.
    /// North: 云顶猫山 + 魔法高塔街; East: 老吴夜市; West: 哈基米奇幻公园; South: 月影码头; Center: 老吴广场与住宅街.
    /// </summary>
    public static class Arena
    {
        public const float HalfW = 44f;
        public const float HalfH = 26f;
        public const float LoopHalfW = 28f;
        public const float LoopHalfH = 14f;

        public static readonly RectA[] Buildings =
        {
            // North-East wizard tower street (6)
            new RectA(-4.0f, 21.5f, 6.0f, 5.4f),
            new RectA(4.5f, 21.8f, 5.2f, 5.0f),
            new RectA(13.0f, 21.2f, 5.6f, 5.6f),
            new RectA(21.5f, 22.0f, 5.0f, 4.6f),
            new RectA(30.0f, 21.4f, 5.8f, 5.6f),
            new RectA(39.0f, 21.6f, 5.2f, 5.0f),
            // South waterfront warehouses / shops (8)
            new RectA(-36.0f, -21.0f, 8.0f, 6.0f),
            new RectA(-25.5f, -21.4f, 7.0f, 5.4f),
            new RectA(-14.0f, -21.2f, 6.0f, 5.6f),
            new RectA(-4.0f, -21.6f, 6.4f, 5.0f),
            new RectA(6.5f, -21.0f, 6.0f, 5.4f),
            new RectA(17.0f, -21.5f, 6.6f, 5.0f),
            new RectA(27.5f, -21.2f, 6.2f, 5.6f),
            new RectA(37.0f, -21.5f, 6.0f, 5.0f),
            // West park pavilion (1)
            new RectA(-38.5f, -10.6f, 4.4f, 3.2f),
            // East night-market inns (2)
            new RectA(38.5f, 10.0f, 6.0f, 4.4f),
            new RectA(38.5f, -10.0f, 6.0f, 4.4f),
            // Center town — north-west row (4)
            new RectA(-23.0f, 8.5f, 4.4f, 4.6f),
            new RectA(-16.8f, 8.5f, 4.4f, 4.6f),
            new RectA(-10.6f, 8.5f, 4.4f, 4.6f),
            new RectA(-4.4f, 8.5f, 4.4f, 4.6f),
            // Center town — north-east row (4)
            new RectA(4.4f, 8.5f, 4.4f, 4.6f),
            new RectA(10.6f, 8.5f, 4.4f, 4.6f),
            new RectA(16.8f, 8.5f, 4.4f, 4.6f),
            new RectA(23.0f, 8.5f, 4.4f, 4.6f),
            // Center town — south-west row (4)
            new RectA(-23.0f, -8.5f, 4.4f, 4.6f),
            new RectA(-16.8f, -8.5f, 4.4f, 4.6f),
            new RectA(-10.6f, -8.5f, 4.4f, 4.6f),
            new RectA(-4.4f, -8.5f, 4.4f, 4.6f),
            // Center town — south-east row (4)
            new RectA(4.4f, -8.5f, 4.4f, 4.6f),
            new RectA(10.6f, -8.5f, 4.4f, 4.6f),
            new RectA(16.8f, -8.5f, 4.4f, 4.6f),
            new RectA(23.0f, -8.5f, 4.4f, 4.6f)
        };

        /// <summary>云顶猫山: four rock blocks forming a massif with a 1.6m mountain pass between the peaks.</summary>
        public static readonly RectA[] Mountains =
        {
            new RectA(-35.0f, 21.6f, 11.0f, 6.2f),  // west massif main
            new RectA(-27.0f, 21.2f, 7.0f, 5.2f),   // west massif shoulder
            new RectA(-18.6f, 21.8f, 6.6f, 5.2f),   // east peak
            new RectA(-13.8f, 22.0f, 5.6f, 4.2f)    // east peak shoulder
        };

        public static bool IsBlocked(Vec2 p, float radius, ulong destroyed = 0)
        {
            for (int i = 0; i < Buildings.Length; i++)
            {
                if (i < 64 && (destroyed & (1UL << i)) != 0) continue;
                Vec2 c = Buildings[i].ClosestPoint(p);
                if (Vec2.SqrDistance(c, p) < radius * radius) return true;
            }
            for (int i = 0; i < Mountains.Length; i++)
            {
                Vec2 c = Mountains[i].ClosestPoint(p);
                if (Vec2.SqrDistance(c, p) < radius * radius) return true;
            }
            return false;
        }

        public static bool InBounds(Vec2 p, float radius)
        {
            return p.X >= -HalfW + radius && p.X <= HalfW - radius &&
                   p.Y >= -HalfH + radius && p.Y <= HalfH - radius;
        }

        public static Vec2 ClampToBounds(Vec2 p, float radius)
        {
            float x = p.X;
            float y = p.Y;
            if (x < -HalfW + radius) x = -HalfW + radius;
            if (x > HalfW - radius) x = HalfW - radius;
            if (y < -HalfH + radius) y = -HalfH + radius;
            if (y > HalfH - radius) y = HalfH - radius;
            return new Vec2(x, y);
        }

        private static Vec2 PushOutRect(Vec2 p, float radius, RectA r)
        {
            Vec2 c = r.ClosestPoint(p);
            float dx = p.X - c.X;
            float dy = p.Y - c.Y;
            float d2 = dx * dx + dy * dy;
            if (d2 < radius * radius)
            {
                if (d2 > 1e-8f)
                {
                    float d = (float)Math.Sqrt(d2);
                    float push = radius - d + 1e-4f;
                    p.X += dx / d * push;
                    p.Y += dy / d * push;
                }
                else
                {
                    float dl = p.X - r.Left;
                    float dr = r.Right - p.X;
                    float db = p.Y - r.Bottom;
                    float dt = r.Top - p.Y;
                    float m = Math.Min(Math.Min(dl, dr), Math.Min(db, dt));
                    if (m == dl) p.X = r.Left - radius - 1e-3f;
                    else if (m == dr) p.X = r.Right + radius + 1e-3f;
                    else if (m == db) p.Y = r.Bottom - radius - 1e-3f;
                    else p.Y = r.Top + radius + 1e-3f;
                }
            }
            return p;
        }

        /// <summary>Pushes a circle out of buildings & mountains and clamps to arena bounds.</summary>
        public static Vec2 ResolveCollision(Vec2 p, float radius, ulong destroyed = 0)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                p = ClampToBounds(p, radius);
                for (int i = 0; i < Buildings.Length; i++)
                {
                    if (i < 64 && (destroyed & (1UL << i)) != 0) continue;
                    p = PushOutRect(p, radius, Buildings[i]);
                }
                for (int i = 0; i < Mountains.Length; i++) p = PushOutRect(p, radius, Mountains[i]);
            }
            return ClampToBounds(p, radius);
        }

        public static float LoopLength => 2f * (LoopHalfW * 2f + LoopHalfH * 2f); // 168

        /// <summary>Position along the clockwise ring road at distance dist (wraps).</summary>
        public static Vec2 LoopPoint(float dist, out Vec2 direction)
        {
            float len = LoopLength;
            dist %= len;
            if (dist < 0f) dist += len;
            float w = LoopHalfW;
            float h = LoopHalfH;

            if (dist < 2f * w)
            {
                direction = new Vec2(1f, 0f);
                return new Vec2(-w + dist, h);
            }
            dist -= 2f * w;
            if (dist < 2f * h)
            {
                direction = new Vec2(0f, -1f);
                return new Vec2(w, h - dist);
            }
            dist -= 2f * h;
            if (dist < 2f * w)
            {
                direction = new Vec2(-1f, 0f);
                return new Vec2(w - dist, -h);
            }
            dist -= 2f * w;
            direction = new Vec2(0f, 1f);
            return new Vec2(-w, -h + dist);
        }

        /// <summary>Distance along the ring road closest to a point (for cars joining the loop).</summary>
        public static float NearestLoopDist(Vec2 p)
        {
            float w = LoopHalfW;
            float h = LoopHalfH;
            float best = float.MaxValue;
            float bestDist = 0f;

            {
                float cx = Clamp(p.X, -w, w);
                float d = Vec2.Distance(p, new Vec2(cx, h));
                if (d < best) { best = d; bestDist = cx - (-w); }
            }
            {
                float cy = Clamp(p.Y, -h, h);
                float d = Vec2.Distance(p, new Vec2(w, cy));
                if (d < best) { best = d; bestDist = 2f * w + (h - cy); }
            }
            {
                float cx = Clamp(p.X, -w, w);
                float d = Vec2.Distance(p, new Vec2(cx, -h));
                if (d < best) { best = d; bestDist = 2f * w + 2f * h + (w - cx); }
            }
            {
                float cy = Clamp(p.Y, -h, h);
                float d = Vec2.Distance(p, new Vec2(-w, cy));
                if (d < best) { best = d; bestDist = 2f * w + 2f * h + 2f * w + (cy - (-h)); }
            }
            return bestDist;
        }

        /// <summary>Shortest distance from a point to the ring-road centerline rectangle.</summary>
        public static float DistanceToLoop(Vec2 p)
        {
            float ax = Math.Abs(p.X);
            float ay = Math.Abs(p.Y);
            float dx = ax - LoopHalfW;
            float dy = ay - LoopHalfH;
            if (dx <= 0f && dy <= 0f)
            {
                float a = -dx;
                float b = -dy;
                return a < b ? a : b;
            }
            float ox = dx > 0f ? dx : 0f;
            float oy = dy > 0f ? dy : 0f;
            return (float)Math.Sqrt(ox * ox + oy * oy);
        }

        public static float Clamp(float v, float a, float b)
        {
            return v < a ? a : (v > b ? b : v);
        }

        public static Vec2 RandomWalkable(ref Rng rng, float margin, float avoidX = 0f, float avoidY = 0f, bool hasAvoid = false, float avoidRadius = 0f)
        {
            for (int i = 0; i < 80; i++)
            {
                float x = rng.Range(-HalfW + margin + 0.5f, HalfW - margin - 0.5f);
                float y = rng.Range(-HalfH + margin + 0.5f, HalfH - margin - 0.5f);
                var p = new Vec2(x, y);
                if (IsBlocked(p, margin + 0.3f)) continue;
                if (hasAvoid && Vec2.SqrDistance(p, new Vec2(avoidX, avoidY)) < avoidRadius * avoidRadius) continue;
                return p;
            }
            return new Vec2(0f, 3.5f);
        }
    }
}
