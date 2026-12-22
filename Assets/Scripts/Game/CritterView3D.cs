using LaoWu.Core;
using UnityEngine;

namespace LaoWu.Game
{
    /// <summary>Tiny block animals (mouse / bird) that wander the streets and trigger the chase reflex.</summary>
    public sealed class CritterView3D
    {
        public GameObject Root;
        private CritterKind _kind;
        private MeshRenderer _shadow;
        private MeshRenderer _hpBg;
        private MeshRenderer _hpFill;
        private const float HpBarWidth = 1.8f;


        public static CritterView3D Create(Transform parent, CritterKind kind, int id)
        {
            BlockKit.Init();
            var v = new CritterView3D { _kind = kind };
            v.Root = new GameObject("Critter" + id + "_" + kind);
            v.Root.transform.SetParent(parent, false);
            Transform t = v.Root.transform;
            if (kind == CritterKind.WalkingFish)
            {
                Color main = (id % 2 == 0) ? new Color(0.98f, 0.56f, 0.24f) : new Color(0.32f, 0.72f, 0.86f);
                Color belly = new Color(1f, 0.88f, 0.7f);
                Color fin = (id % 2 == 0) ? new Color(0.96f, 0.36f, 0.2f) : new Color(0.22f, 0.5f, 0.72f);
                // upright fish standing on two little legs (~0.8m tall)
                BlockKit.Part(t, "Body", BlockKit.UnitBox, main, new Vector3(0f, 0.5f, 0f), Vector3.zero, new Vector3(0.44f, 0.62f, 0.34f));
                BlockKit.Part(t, "Belly", BlockKit.UnitBox, belly, new Vector3(0f, 0.46f, 0.15f), Vector3.zero, new Vector3(0.32f, 0.44f, 0.1f));
                BlockKit.Part(t, "Tail", BlockKit.UnitBox, fin, new Vector3(0f, 0.5f, -0.27f), new Vector3(-22f, 0f, 0f), new Vector3(0.36f, 0.44f, 0.1f));
                BlockKit.Part(t, "Dorsal", BlockKit.UnitBox, fin, new Vector3(0f, 0.86f, -0.02f), new Vector3(0f, 0f, 0f), new Vector3(0.12f, 0.18f, 0.28f));
                BlockKit.Part(t, "FinL", BlockKit.UnitBox, fin, new Vector3(-0.27f, 0.5f, 0.05f), new Vector3(0f, 0f, 28f), new Vector3(0.08f, 0.24f, 0.18f));
                BlockKit.Part(t, "FinR", BlockKit.UnitBox, fin, new Vector3(0.27f, 0.5f, 0.05f), new Vector3(0f, 0f, -28f), new Vector3(0.08f, 0.24f, 0.18f));
                BlockKit.Part(t, "EyeL", BlockKit.UnitBox, new Color(0.98f, 0.98f, 0.96f), new Vector3(-0.13f, 0.66f, 0.19f), Vector3.zero, new Vector3(0.12f, 0.14f, 0.06f));
                BlockKit.Part(t, "EyeR", BlockKit.UnitBox, new Color(0.98f, 0.98f, 0.96f), new Vector3(0.13f, 0.66f, 0.19f), Vector3.zero, new Vector3(0.12f, 0.14f, 0.06f));
                BlockKit.Part(t, "PupilL", BlockKit.UnitBox, new Color(0.08f, 0.08f, 0.1f), new Vector3(-0.13f, 0.65f, 0.225f), Vector3.zero, new Vector3(0.05f, 0.07f, 0.03f));
                BlockKit.Part(t, "PupilR", BlockKit.UnitBox, new Color(0.08f, 0.08f, 0.1f), new Vector3(0.13f, 0.65f, 0.225f), Vector3.zero, new Vector3(0.05f, 0.07f, 0.03f));
                BlockKit.Part(t, "Mouth", BlockKit.UnitBox, new Color(0.55f, 0.2f, 0.2f), new Vector3(0f, 0.38f, 0.185f), Vector3.zero, new Vector3(0.18f, 0.05f, 0.04f));
                BlockKit.Part(t, "LegL", BlockKit.UnitBox, fin, new Vector3(-0.13f, 0.12f, 0f), Vector3.zero, new Vector3(0.11f, 0.24f, 0.12f));
                BlockKit.Part(t, "LegR", BlockKit.UnitBox, fin, new Vector3(0.13f, 0.12f, 0f), Vector3.zero, new Vector3(0.11f, 0.24f, 0.12f));
                v._shadow = BlockKit.Part(t, "Shadow", BlockKit.Disc, new Color(0f, 0f, 0f, 0.28f), new Vector3(0f, 0.02f, 0f), Vector3.zero, new Vector3(0.7f, 1f, 0.6f), true);
                return v;
            }
            if (kind == CritterKind.GiantRat)
            {
                Color fur = new Color(0.34f, 0.3f, 0.3f);
                Color belly = new Color(0.56f, 0.48f, 0.46f);
                Color eye = new Color(1f, 0.18f, 0.12f);
                // oversized body (about 2.4m long, 1.1m tall)
                BlockKit.Part(t, "Body", BlockKit.UnitBox, fur, new Vector3(0f, 0.62f, 0f), Vector3.zero, new Vector3(0.95f, 0.85f, 1.65f));
                BlockKit.Part(t, "Back", BlockKit.UnitBox, Color.Lerp(fur, Color.black, 0.25f), new Vector3(0f, 1.02f, -0.1f), Vector3.zero, new Vector3(0.72f, 0.28f, 1.25f));
                BlockKit.Part(t, "Belly", BlockKit.UnitBox, belly, new Vector3(0f, 0.32f, 0.08f), Vector3.zero, new Vector3(0.78f, 0.3f, 1.25f));
                BlockKit.Part(t, "Head", BlockKit.UnitBox, fur, new Vector3(0f, 0.72f, 1.0f), Vector3.zero, new Vector3(0.74f, 0.66f, 0.7f));
                BlockKit.Part(t, "Snout", BlockKit.UnitBox, Color.Lerp(belly, Color.white, 0.25f), new Vector3(0f, 0.62f, 1.42f), Vector3.zero, new Vector3(0.46f, 0.38f, 0.34f));
                BlockKit.Part(t, "Nose", BlockKit.UnitBox, new Color(0.96f, 0.5f, 0.56f), new Vector3(0f, 0.7f, 1.61f), Vector3.zero, new Vector3(0.18f, 0.16f, 0.1f));
                BlockKit.Part(t, "ToothL", BlockKit.UnitBox, new Color(0.98f, 0.96f, 0.88f), new Vector3(-0.11f, 0.46f, 1.52f), new Vector3(8f, 0f, 0f), new Vector3(0.1f, 0.26f, 0.08f));
                BlockKit.Part(t, "ToothR", BlockKit.UnitBox, new Color(0.98f, 0.96f, 0.88f), new Vector3(0.11f, 0.46f, 1.52f), new Vector3(8f, 0f, 0f), new Vector3(0.1f, 0.26f, 0.08f));
                BlockKit.Part(t, "EyeL", BlockKit.UnitBox, eye, new Vector3(-0.26f, 0.86f, 1.32f), Vector3.zero, new Vector3(0.14f, 0.12f, 0.08f));
                BlockKit.Part(t, "EyeR", BlockKit.UnitBox, eye, new Vector3(0.26f, 0.86f, 1.32f), Vector3.zero, new Vector3(0.14f, 0.12f, 0.08f));
                BlockKit.Part(t, "EarL", BlockKit.UnitBox, new Color(0.86f, 0.56f, 0.6f), new Vector3(-0.34f, 1.14f, 0.92f), new Vector3(0f, 0f, 18f), new Vector3(0.3f, 0.34f, 0.12f));
                BlockKit.Part(t, "EarR", BlockKit.UnitBox, new Color(0.86f, 0.56f, 0.6f), new Vector3(0.34f, 1.14f, 0.92f), new Vector3(0f, 0f, -18f), new Vector3(0.3f, 0.34f, 0.12f));
                BlockKit.Part(t, "WhiskerL1", BlockKit.UnitBox, new Color(0.9f, 0.88f, 0.84f), new Vector3(-0.4f, 0.62f, 1.52f), new Vector3(0f, 0f, 14f), new Vector3(0.46f, 0.03f, 0.03f));
                BlockKit.Part(t, "WhiskerR1", BlockKit.UnitBox, new Color(0.9f, 0.88f, 0.84f), new Vector3(0.4f, 0.62f, 1.52f), new Vector3(0f, 0f, -14f), new Vector3(0.46f, 0.03f, 0.03f));
                BlockKit.Part(t, "WhiskerL2", BlockKit.UnitBox, new Color(0.9f, 0.88f, 0.84f), new Vector3(-0.38f, 0.5f, 1.5f), new Vector3(0f, 0f, 34f), new Vector3(0.36f, 0.03f, 0.03f));
                BlockKit.Part(t, "WhiskerR2", BlockKit.UnitBox, new Color(0.9f, 0.88f, 0.84f), new Vector3(0.38f, 0.5f, 1.5f), new Vector3(0f, 0f, -34f), new Vector3(0.36f, 0.03f, 0.03f));
                // four big paws
                BlockKit.Part(t, "LegFL", BlockKit.UnitBox, fur, new Vector3(-0.36f, 0.2f, 0.62f), Vector3.zero, new Vector3(0.26f, 0.4f, 0.32f));
                BlockKit.Part(t, "LegFR", BlockKit.UnitBox, fur, new Vector3(0.36f, 0.2f, 0.62f), Vector3.zero, new Vector3(0.26f, 0.4f, 0.32f));
                BlockKit.Part(t, "LegBL", BlockKit.UnitBox, fur, new Vector3(-0.36f, 0.2f, -0.58f), Vector3.zero, new Vector3(0.3f, 0.4f, 0.36f));
                BlockKit.Part(t, "LegBR", BlockKit.UnitBox, fur, new Vector3(0.36f, 0.2f, -0.58f), Vector3.zero, new Vector3(0.3f, 0.4f, 0.36f));
                // long segmented tail
                BlockKit.Part(t, "Tail1", BlockKit.UnitBox, new Color(0.82f, 0.6f, 0.58f), new Vector3(0f, 0.5f, -1.15f), new Vector3(18f, 0f, 0f), new Vector3(0.12f, 0.12f, 0.8f));
                BlockKit.Part(t, "Tail2", BlockKit.UnitBox, new Color(0.82f, 0.6f, 0.58f), new Vector3(0f, 0.36f, -1.72f), new Vector3(32f, 0f, 0f), new Vector3(0.1f, 0.1f, 0.72f));
                BlockKit.Part(t, "Tail3", BlockKit.UnitBox, new Color(0.86f, 0.66f, 0.64f), new Vector3(0f, 0.14f, -2.14f), new Vector3(52f, 0f, 0f), new Vector3(0.08f, 0.08f, 0.6f));
                v._shadow = BlockKit.Part(t, "Shadow", BlockKit.Disc, new Color(0f, 0f, 0f, 0.34f), new Vector3(0f, 0.025f, 0f), Vector3.zero, new Vector3(2.2f, 1f, 3.2f), true);
                v._hpBg = BlockKit.Part(t, "HpBg", BlockKit.UnitBox, new Color(0.05f, 0.05f, 0.07f, 0.85f), new Vector3(0f, 2.35f, 0f), Vector3.zero, new Vector3(HpBarWidth + 0.12f, 0.2f, 0.16f));
                v._hpFill = BlockKit.Part(t, "HpFill", BlockKit.UnitBox, new Color(0.9f, 0.22f, 0.18f), new Vector3(0f, 2.35f, 0.09f), Vector3.zero, new Vector3(HpBarWidth, 0.13f, 0.05f));
                return v;
            }
            if (kind == CritterKind.Mouse)
            {
                Color fur = new Color(0.52f, 0.5f, 0.48f);
                BlockKit.Part(t, "Body", BlockKit.UnitBox, fur, new Vector3(0f, 0.11f, 0f), Vector3.zero, new Vector3(0.2f, 0.13f, 0.26f));
                BlockKit.Part(t, "Head", BlockKit.UnitBox, Color.Lerp(fur, Color.white, 0.25f), new Vector3(0f, 0.12f, 0.16f), Vector3.zero, new Vector3(0.14f, 0.12f, 0.13f));
                BlockKit.Part(t, "EarL", BlockKit.UnitBox, new Color(0.88f, 0.62f, 0.64f), new Vector3(-0.06f, 0.2f, 0.13f), Vector3.zero, new Vector3(0.06f, 0.07f, 0.04f));
                BlockKit.Part(t, "EarR", BlockKit.UnitBox, new Color(0.88f, 0.62f, 0.64f), new Vector3(0.06f, 0.2f, 0.13f), Vector3.zero, new Vector3(0.06f, 0.07f, 0.04f));
                BlockKit.Part(t, "Nose", BlockKit.UnitBox, new Color(0.95f, 0.6f, 0.65f), new Vector3(0f, 0.11f, 0.235f), Vector3.zero, new Vector3(0.04f, 0.04f, 0.03f));
                BlockKit.Part(t, "Tail", BlockKit.UnitBox, new Color(0.8f, 0.65f, 0.62f), new Vector3(0f, 0.1f, -0.2f), new Vector3(-12f, 0f, 0f), new Vector3(0.035f, 0.035f, 0.22f));
            }
            else
            {
                Color feather = new Color(0.58f, 0.44f, 0.3f);
                BlockKit.Part(t, "Body", BlockKit.UnitBox, feather, new Vector3(0f, 0.17f, 0f), Vector3.zero, new Vector3(0.2f, 0.17f, 0.26f));
                BlockKit.Part(t, "Head", BlockKit.UnitBox, Color.Lerp(feather, Color.white, 0.2f), new Vector3(0f, 0.3f, 0.12f), Vector3.zero, new Vector3(0.13f, 0.13f, 0.13f));
                BlockKit.Part(t, "Beak", BlockKit.UnitBox, new Color(0.96f, 0.75f, 0.22f), new Vector3(0f, 0.29f, 0.21f), Vector3.zero, new Vector3(0.06f, 0.05f, 0.09f));
                BlockKit.Part(t, "WingL", BlockKit.UnitBox, Color.Lerp(feather, Color.black, 0.25f), new Vector3(-0.13f, 0.2f, -0.02f), new Vector3(0f, 0f, 20f), new Vector3(0.05f, 0.14f, 0.2f));
                BlockKit.Part(t, "WingR", BlockKit.UnitBox, Color.Lerp(feather, Color.black, 0.25f), new Vector3(0.13f, 0.2f, -0.02f), new Vector3(0f, 0f, -20f), new Vector3(0.05f, 0.14f, 0.2f));
                BlockKit.Part(t, "BeakTip", BlockKit.UnitBox, new Color(0.95f, 0.82f, 0.3f), new Vector3(0f, 0.29f, 0.26f), Vector3.zero, new Vector3(0.035f, 0.035f, 0.05f));
            }
            v._shadow = BlockKit.Part(t, "Shadow", BlockKit.Disc, new Color(0f, 0f, 0f, 0.26f), new Vector3(0f, 0.02f, 0f), Vector3.zero, new Vector3(0.45f, 1f, 0.5f), true);
            return v;
        }

        public void Update(Critter cr, float time)
        {
            Root.SetActive(true);
            float hop = 0f;
            if (_kind == CritterKind.WalkingFish)
            {
                hop = Mathf.Abs(Mathf.Sin(time * 11f + cr.Id)) * 0.09f;
                Root.transform.position = new Vector3(cr.Pos.X, hop, cr.Pos.Y);
                float yawF = 90f - cr.Facing * Mathf.Rad2Deg;
                Root.transform.rotation = Quaternion.Euler(0f, yawF, Mathf.Sin(time * 11f + cr.Id) * 7f);
                return;
            }
            if (_kind == CritterKind.GiantRat)
            {
                hop = Mathf.Abs(Mathf.Sin(time * 9f + cr.Id)) * 0.09f;
                Root.transform.position = new Vector3(cr.Pos.X, hop, cr.Pos.Y);
                float yawG = 90f - cr.Facing * Mathf.Rad2Deg;
                Root.transform.rotation = Quaternion.Euler(0f, yawG, Mathf.Sin(time * 9f + cr.Id) * 3f);
                if (_hpFill != null)
                {
                    float maxHp = cr.MaxHp > 0.01f ? cr.MaxHp : 30f;
                    float ratio = Mathf.Clamp01(cr.Hp / maxHp);
                    float w = Mathf.Max(0.02f, HpBarWidth * ratio);
                    _hpFill.transform.localPosition = new Vector3(-HpBarWidth * 0.5f + w * 0.5f, 2.35f, 0.09f);
                    _hpFill.transform.localScale = new Vector3(w, 0.13f, 0.05f);
                    Color hc = ratio > 0.5f ? Color.Lerp(new Color(0.96f, 0.78f, 0.22f), new Color(0.3f, 0.86f, 0.36f), (ratio - 0.5f) * 2f)
                                            : Color.Lerp(new Color(0.92f, 0.2f, 0.16f), new Color(0.96f, 0.78f, 0.22f), ratio * 2f);
                    BlockKit.SetColor(_hpFill, hc);
                }
                return;
            }
            if (_kind == CritterKind.Bird) hop = Mathf.Abs(Mathf.Sin(time * 9f + cr.Id)) * 0.07f;
            else hop = Mathf.Abs(Mathf.Sin(time * 16f + cr.Id)) * 0.015f;
            Root.transform.position = new Vector3(cr.Pos.X, hop, cr.Pos.Y);
            float yaw = 90f - cr.Facing * Mathf.Rad2Deg;
            Root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        public void Hide()
        {
            Root.SetActive(false);
        }
    }
}
