using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The soot under the burnt-out cars of the fallen streets, drawn like the ground under any other fire (<see cref="Scorches"/>):
    /// thinner and thinner towards its edge, with the joints of the pavement in it. The nearest few have it; it fades out where it
    /// could no longer be told from the shadow of the car.
    /// </summary>
    internal sealed class WreckSoot
    {
        private const int Most = 14;
        private const float Near = 70f, Far = 95f;

        // How far it reaches to the sides of the car and along it, and how deep into uneven ground.
        private const float Aside = 2.1f, Along = 3.7f, Deep = 0.8f;

        private static readonly int BurnId = Shader.PropertyToID("_Burn"), KindId = Shader.PropertyToID("_Kind");

        private readonly GameController _gc;
        private readonly Material _material;
        private readonly Transform[] _at = new Transform[Most];
        private readonly MeshRenderer[] _drawn = new MeshRenderer[Most];
        private readonly DecorPiece[] _of = new DecorPiece[Most];
        private readonly float[] _strength = new float[Most];
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private readonly List<DecorPiece> _near = new List<DecorPiece>();
        private readonly System.Comparison<DecorPiece> _nearer;
        private Vec3 _eye;
        private float _look;
        private int _used;
        private bool _depth = true;

        /// <summary>How many are on show now.</summary>
        internal int Shown => _used;

        internal WreckSoot(GameController gc, Transform parent)
        {
            _gc = gc;
            _material = FireMaterials.Load("Scorch");
            _nearer = (a, b) => Vec3.DistanceXZ(a.At, _eye).CompareTo(Vec3.DistanceXZ(b.At, _eye));
            Mesh box = MeshFactory.Box(Vector3.one);
            for (int i = 0; i < Most; i++)
            {
                var go = new GameObject("Soot " + i);
                go.transform.SetParent(parent, false);
                _at[i] = go.transform;
                _drawn[i] = Puffs.Draw(go, box, _material);
            }
        }

        internal void Dispose() => Object.Destroy(_material);

        internal void Update(Vector3 eye, float dt)
        {
            if (_gc.Chunks == null || (_used == 0 && _gc.Session.Outbreak == null)) return;
            bool depth = FireMaterials.HasDepth;
            if (depth != _depth)
            {
                _depth = depth;
                _material.SetFloat("_DepthTest", (float)(depth ? CompareFunction.Always : CompareFunction.LessEqual));
            }
            _eye = eye.ToSim();
            _look -= dt;
            if (_look <= 0f)
            {
                _look = 0.5f;
                _near.Clear();
                _gc.Chunks.BurntNear(_eye, Far, _near);
                if (_near.Count > Most) _near.Sort(_nearer);
                int count = Mathf.Min(_near.Count, Most);
                for (int i = 0; i < Most; i++)
                {
                    _drawn[i].enabled = i < count;
                    if (i >= count || (i < _used && _of[i].Seed == _near[i].Seed && _of[i].At.Equals(_near[i].At))) continue;
                    _of[i] = _near[i];
                    _strength[i] = -1f;
                }
                _used = count;
            }
            for (int i = 0; i < _used; i++)
            {
                // The origin of the scene moves with the survivor.
                Vec3 at = _of[i].At;
                Vector3 here = at.ToUnity();
                if (_strength[i] < 0f) Lay(i, here);
                else if (_at[i].position != here) _at[i].position = here;
                float strength = Mathf.InverseLerp(Far, Near, Vec3.DistanceXZ(at, _eye));
                if (Mathf.Abs(strength - _strength[i]) < 0.01f) continue;
                _strength[i] = strength;
                _block.SetVector(BurnId, new Vector4(strength, 0f, 0.12f, (_of[i].Seed & 1023) * 0.017f));
                _block.SetVector(KindId, Vector4.zero);
                _drawn[i].SetPropertyBlock(_block);
            }
        }

        // Along the car, and with the slope of the street.
        private void Lay(int i, Vector3 here)
        {
            Vec3 at = _of[i].At;
            WorldLayout layout = _gc.Session.World.Layout;
            Quaternion turn = Quaternion.Euler(0f, _of[i].Yaw, 0f);
            Vector3 along = turn * Vector3.forward * 2f, aside = turn * Vector3.right * 1.2f;
            float Height(Vector3 off) => layout.HeightAt(at.X + off.x, at.Z + off.z);
            along.y = (Height(along) - Height(-along)) * 0.5f;
            aside.y = (Height(aside) - Height(-aside)) * 0.5f;
            _at[i].SetPositionAndRotation(here, Quaternion.LookRotation(along, Vector3.Cross(along, aside)));
            _at[i].localScale = new Vector3(Aside * 2f, Deep, Along * 2f);
        }
    }
}
