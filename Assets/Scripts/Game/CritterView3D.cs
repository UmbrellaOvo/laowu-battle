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

        public static CritterView3D Create(Transform parent, CritterKind kind, int id)
        {
            BlockKit.Init();
            var v = new CritterView3D { _kind = kind };
            v.Root = new GameObject("Critter" + id + "_" + kind);
            v.Root.transform.SetParent(parent, false);
            Transform t = v.Root.transform;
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
