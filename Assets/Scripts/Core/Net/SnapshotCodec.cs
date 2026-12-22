using System;
using System.Collections.Generic;
using System.IO;

namespace LaoWu.Core.Net
{
    /// <summary>Compact binary snapshot of the whole match world, plus UDP chunking (v4: scoring + camouflage ext byte).</summary>
    public static class SnapshotCodec
    {
        public const int MaxChunk = 1100;

        private static byte ClampByte(float v)
        {
            int i = (int)Math.Round(v);
            if (i < 0) return 0;
            if (i > 255) return 255;
            return (byte)i;
        }

        private static short QuantizeAngle(float f)
        {
            while (f > Math.PI) f -= (float)(Math.PI * 2.0);
            while (f < -Math.PI) f += (float)(Math.PI * 2.0);
            return (short)Math.Max(short.MinValue, Math.Min(short.MaxValue, Math.Round(f * 10000.0 / Math.PI)));
        }

        public static byte[] Encode(IMatchView view)
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                w.Write(view.Tick);
                w.Write(view.Time);
                w.Write((byte)view.ActiveRule);
                w.Write(view.RuleTimeLeft);
                w.Write(view.RuleDuration);
                w.Write(view.RuleZoneCenter.X);
                w.Write(view.RuleZoneCenter.Y);
                w.Write(view.RuleZoneRadius);
                w.Write((sbyte)(view.RuleTabooCatId >= 0 && view.RuleTabooCatId < 120 ? view.RuleTabooCatId : -1));
                w.Write((byte)view.PendingRule);
                w.Write(view.RulePrepLeft);
                w.Write(view.MeteorPos.X);
                w.Write(view.MeteorPos.Y);
                w.Write(view.MeteorTimer);
                w.Write(view.MeteorFxTimer);
                w.Write((byte)view.MapEvent);
                w.Write(view.MapEventPos.X);
                w.Write(view.MapEventPos.Y);
                w.Write(view.MapEventTarget.X);
                w.Write(view.MapEventTarget.Y);
                w.Write(view.MapEventTimer);
                w.Write(view.MapEventWarn);
                w.Write(view.BuildingDownMask);

                List<Cat> cats = view.Cats;
                w.Write((ushort)cats.Count);
                for (int i = 0; i < cats.Count; i++)
                {
                    Cat c = cats[i];
                    w.Write(c.Pos.X);
                    w.Write(c.Pos.Y);
                    w.Write(QuantizeAngle(c.Facing));
                    w.Write(ClampByte(c.Hp));
                    byte flags = 0;
                    if (c.Dead) flags |= 1;
                    if (c.IsHidden) flags |= 2;
                    if (c.UnderBoxId >= 0) flags |= 4;
                    if (c.State == CatState.Grooming || c.State == CatState.Using) flags |= 8;
                    int rt = c.State == CatState.Reflex ? (int)c.Reflex : 0;
                    if (rt < 0) rt = 0;
                    if (rt > 7) rt = 7;
                    flags |= (byte)(rt << 4);
                    if (c.AttackAnimTimer > 0f) flags |= 128;
                    w.Write(flags);
                    w.Write(ClampByte(c.StateTimer * 10f));
                    w.Write(ClampByte(c.MarkedTimer * 10f));
                    w.Write(ClampByte(c.GazeTimer * 10f));
                    sbyte gt = c.GazeTargetId >= 0 && c.GazeTargetId < cats.Count && c.GazeTargetId < 120 ? (sbyte)c.GazeTargetId : (sbyte)-1;
                    w.Write(gt);
                    w.Write(ClampByte(c.ReflexTimer * 10f));
                    w.Write((byte)c.Busy);
                    w.Write(ClampByte(c.Kills));
                    w.Write(ClampByte(c.BuffClawsCount));
                    float stMax = view.Config.StaminaMax > 0.01f ? view.Config.StaminaMax : 10f;
                    w.Write(ClampByte(c.Stamina / stMax * 250f));
                    w.Write(ClampByte(c.SkillCooldown * 10f));
                    byte misc = 0;
                    if (c.IsSprinting) misc |= 1;
                    if (c.StegoTimer > 0f) misc |= 2;
                    if (c.State == CatState.PlayDead) misc |= 4;
                    if (c.HeavyWindup > 0f || c.HeavyDashTimer > 0f || c.HeavyRecover > 0f || c.SkillAnimTimer > 0f) misc |= 8;
                    if (c.ChewTimer > 0.6f) misc |= 16;
                    if (c.Carry == CarryKind.Bell) misc |= 32;
                    if (c.HissTimer > 0f) misc |= 64;
                    if (c.YowlTimer > 0f) misc |= 128;
                    w.Write(misc);
                    // v4: scores, exploration/item codex masks and camouflage state
                    w.Write(ClampByte(c.ScoreTotal));
                    w.Write(ClampByte(c.ScoreHide));
                    w.Write(ClampByte(c.ScoreExplore));
                    w.Write(ClampByte(c.ScoreRules));
                    w.Write(ClampByte(c.ScoreItems));
                    w.Write(ClampByte(c.ScoreCombat));
                    w.Write((byte)(c.ExploreMask & 0xFF));
                    w.Write(c.ItemMask);
                    byte ext = 0;
                    if (c.WearingBag) ext |= 1;
                    if (c.State == CatState.Perch) ext |= 2;
                    if (c.GroomDutyActive) ext |= 4;
                    if (c.InDarkZone) ext |= 8;
                    if (c.InPuddle) ext |= 16;
                    if (c.IsStealthActive) ext |= 32;
                    if (c.ProtestTimer > 0f) ext |= 64;
                    if (c.WetTimer > 0f) ext |= 128;
                    w.Write(ext);
                    w.Write(ClampByte(c.ChewTimer * 10f));
                    w.Write(ClampByte(c.RhythmHits));
                    w.Write(ClampByte(c.RhythmMisses));
                    // v5: mouth carry & tool/status effects
                    bool keepId = c.CarryPropId >= 0 && (c.Carry == CarryKind.Prop || c.Carry == CarryKind.Bell);
                    w.Write((byte)(keepId ? ClampByte(c.CarryPropId) : 255));
                    w.Write(ClampByte(c.InvisTimer * 10f));
                    w.Write(ClampByte(c.ClothTimer * 10f));
                    w.Write(ClampByte(c.ClothGroomTimer * 10f));
                    w.Write(ClampByte(c.AirTimer * 10f));
                    w.Write(ClampByte(c.GlowTimer * 10f));
                    w.Write(ClampByte(c.SkateDurability));
                    byte ext2 = 0;
                    if (c.BalloonShield) ext2 |= 1;
                    if (c.SkateRiding) ext2 |= 2;
                    if (c.KnifeSpinning) ext2 |= 4;
                    if (c.State == CatState.Airborne) ext2 |= 8;
                    w.Write(ext2);
                }

                List<Vehicle> vehicles = view.Vehicles;
                w.Write((byte)Math.Min(255, vehicles.Count));
                for (int i = 0; i < vehicles.Count && i < 255; i++)
                {
                    Vehicle v = vehicles[i];
                    w.Write(v.Pos.X);
                    w.Write(v.Pos.Y);
                    w.Write(v.Dir.X);
                    w.Write(v.Dir.Y);
                    w.Write((byte)((v.Parked ? 1 : 0) | (v.Wrecked ? 2 : 0)));
                }

                int lightCount = 0;
                List<LightSpot> lights = view.Lights;
                for (int i = 0; i < lights.Count; i++) if (lights[i].Active) lightCount++;
                if (lightCount > 255) lightCount = 255;
                w.Write((byte)lightCount);
                int written = 0;
                for (int i = 0; i < lights.Count && written < lightCount; i++)
                {
                    if (!lights[i].Active) continue;
                    w.Write(lights[i].Pos.X);
                    w.Write(lights[i].Pos.Y);
                    written++;
                }

                List<Prop> props = view.Props;
                int pc = Math.Min(255, props.Count);
                w.Write((byte)pc);
                for (int i = 0; i < pc; i++)
                {
                    Prop p = props[i];
                    byte st = 0;
                    if (p.Available) st |= 1;
                    if (p.Toppled) st |= 2;
                    if (p.Broken) st |= 4;
                    if (p.On) st |= 8;
                    if (p.Bouncy) st |= 16;
                    if (p.Respawning) st |= 32;
                    if (p.Carried) st |= 64;
                    if (p.InFlight) st |= 128;
                    w.Write(st);
                    w.Write(ClampByte(p.Hp));
                    w.Write(ClampByte(p.Timer * 10f));
                    w.Write(p.Pos.X);
                    w.Write(p.Pos.Y);
                }

                var activeCritters = new List<Critter>();
                List<Critter> critters = view.Critters;
                for (int i = 0; i < critters.Count; i++) if (critters[i].Active) activeCritters.Add(critters[i]);
                int cc = Math.Min(255, activeCritters.Count);
                w.Write((byte)cc);
                for (int i = 0; i < cc; i++)
                {
                    Critter cr = activeCritters[i];
                    w.Write((byte)cr.Kind);
                    w.Write(cr.Pos.X);
                    w.Write(cr.Pos.Y);
                    w.Write(QuantizeAngle(cr.Facing));
                    w.Write(ClampByte(cr.Hp));
                }

                return ms.ToArray();
            }
        }

        public static List<byte[]> Fragment(byte[] payload, ushort snapId)
        {
            int count = (payload.Length + MaxChunk - 1) / MaxChunk;
            if (count < 1) count = 1;
            if (count > 255) count = 255;
            var packets = new List<byte[]>(count);
            for (int i = 0; i < count; i++)
            {
                int off = i * MaxChunk;
                int len = Math.Min(MaxChunk, payload.Length - off);
                if (len < 0) len = 0;
                byte[] p = new byte[5 + len];
                p[0] = NetMsg.UdpSnapshotChunk;
                p[1] = (byte)(snapId & 0xFF);
                p[2] = (byte)(snapId >> 8);
                p[3] = (byte)i;
                p[4] = (byte)count;
                if (len > 0) Buffer.BlockCopy(payload, off, p, 5, len);
                packets.Add(p);
            }
            return packets;
        }
    }
}
