using System.Collections.Generic;
using LaoWu.Core;
using UnityEngine;

namespace LaoWu.Game
{
    /// <summary>Blocky 3D car built from boxes + cylinder wheels; forward is local +Z.</summary>
    public sealed class VehicleView3D
    {
        public GameObject Root;
        private MeshRenderer _body, _chassis, _cabin, _windFront, _windRear;
        private readonly List<MeshRenderer> _headlights = new List<MeshRenderer>();
        private readonly List<MeshRenderer> _taillights = new List<MeshRenderer>();
        private float _len, _wid;

        public static VehicleView3D Create(Transform parent, Vehicle v)
        {
            BlockKit.Init();
            var vw = new VehicleView3D { _len = v.Length, _wid = v.Width };
            vw.Root = new GameObject("Car3D" + v.Id);
            vw.Root.transform.SetParent(parent, false);
            Transform t = vw.Root.transform;
            float L = v.Length;
            float W = v.Width;

            vw._chassis = BlockKit.Part(t, "Chassis", BlockKit.UnitBox, new Color(0.16f, 0.16f, 0.18f), new Vector3(0f, 0.28f, 0f), Vector3.zero, new Vector3(W * 0.88f, 0.2f, L * 0.86f));
            vw._body = BlockKit.Part(t, "Body", BlockKit.UnitBox, new Color(0.82f, 0.24f, 0.2f), new Vector3(0f, 0.52f, 0f), Vector3.zero, new Vector3(W * 0.96f, 0.42f, L * 0.94f));
            vw._cabin = BlockKit.Part(t, "Cabin", BlockKit.UnitBox, new Color(0.9f, 0.32f, 0.26f), new Vector3(0f, 0.9f, -L * 0.05f), Vector3.zero, new Vector3(W * 0.8f, 0.4f, L * 0.44f));
            vw._windFront = BlockKit.Part(t, "WindFront", BlockKit.UnitBox, new Color(0.18f, 0.28f, 0.42f), new Vector3(0f, 0.93f, L * 0.19f), new Vector3(-8f, 0f, 0f), new Vector3(W * 0.72f, 0.25f, 0.06f));
            vw._windRear = BlockKit.Part(t, "WindRear", BlockKit.UnitBox, new Color(0.16f, 0.25f, 0.38f), new Vector3(0f, 0.93f, -L * 0.28f), new Vector3(8f, 0f, 0f), new Vector3(W * 0.72f, 0.23f, 0.06f));

            Color tire = new Color(0.09f, 0.09f, 0.11f);
            float[] wx = { W * 0.49f, -W * 0.49f, W * 0.49f, -W * 0.49f };
            float[] wz = { L * 0.3f, L * 0.3f, -L * 0.3f, -L * 0.3f };
            for (int i = 0; i < 4; i++)
            {
                BlockKit.Part(t, "Wheel" + i, BlockKit.Cylinder, tire, new Vector3(wx[i], 0.27f, wz[i]), new Vector3(0f, 0f, 90f), new Vector3(0.54f, 0.2f, 0.54f));
            }
            for (int i = 0; i < 2; i++)
            {
                float x = (i == 0 ? 1f : -1f) * W * 0.28f;
                vw._headlights.Add(BlockKit.Part(t, "Headlight" + i, BlockKit.UnitBox, new Color(1f, 0.93f, 0.66f), new Vector3(x, 0.56f, L * 0.47f + 0.02f), Vector3.zero, new Vector3(0.22f, 0.12f, 0.05f)));
                vw._taillights.Add(BlockKit.Part(t, "Taillight" + i, BlockKit.UnitBox, new Color(0.95f, 0.25f, 0.2f), new Vector3(x, 0.56f, -L * 0.47f - 0.02f), Vector3.zero, new Vector3(0.22f, 0.11f, 0.05f)));
            }
            BlockKit.Part(t, "CarShadow", BlockKit.Disc, new Color(0f, 0f, 0f, 0.32f), new Vector3(0f, 0.024f, 0f), Vector3.zero, new Vector3(W * 1.3f, 1f, L * 1.1f), true);
            vw.Update(v, v.Pos, v.Pos, 1f, 0f);
            return vw;
        }

        public void Update(Vehicle v, Vec2 prev, Vec2 cur, float alpha, float time)
        {
            Vec2 p = Vec2.Lerp(prev, cur, alpha);
            float yaw = Mathf.Atan2(v.Dir.X, v.Dir.Y) * Mathf.Rad2Deg;
            if (v.Wrecked)
            {
                Root.transform.position = new Vector3(p.X, 0.08f, p.Y);
                Root.transform.rotation = Quaternion.Euler(7f, yaw + 18f, 14f);
                BlockKit.SetColor(_body, new Color(0.24f, 0.22f, 0.24f));
                BlockKit.SetColor(_cabin, new Color(0.3f, 0.27f, 0.28f));
                BlockKit.SetColor(_chassis, new Color(0.1f, 0.1f, 0.11f));
                BlockKit.SetColor(_windFront, new Color(0.1f, 0.14f, 0.18f));
                BlockKit.SetColor(_windRear, new Color(0.09f, 0.12f, 0.16f));
                for (int i = 0; i < _headlights.Count; i++) _headlights[i].enabled = false;
                for (int i = 0; i < _taillights.Count; i++) _taillights[i].enabled = false;
                return;
            }
            Root.transform.position = new Vector3(p.X, 0f, p.Y);
            Root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            for (int i = 0; i < _headlights.Count; i++) _headlights[i].enabled = true;
            for (int i = 0; i < _taillights.Count; i++) _taillights[i].enabled = true;

            if (v.Parked)
            {
                BlockKit.SetColor(_body, new Color(0.38f, 0.53f, 0.74f));
                BlockKit.SetColor(_cabin, new Color(0.46f, 0.62f, 0.82f));
                BlockKit.SetColor(_chassis, new Color(0.16f, 0.16f, 0.18f));
                BlockKit.SetColor(_windFront, new Color(0.18f, 0.28f, 0.42f));
                BlockKit.SetColor(_windRear, new Color(0.16f, 0.25f, 0.38f));
            }
            else
            {
                BlockKit.SetColor(_body, new Color(0.84f, 0.25f, 0.2f));
                BlockKit.SetColor(_cabin, new Color(0.92f, 0.33f, 0.26f));
                BlockKit.SetColor(_chassis, new Color(0.15f, 0.15f, 0.17f));
                BlockKit.SetColor(_windFront, new Color(0.18f, 0.28f, 0.42f));
                BlockKit.SetColor(_windRear, new Color(0.16f, 0.25f, 0.38f));
            }
        }
    }
}
