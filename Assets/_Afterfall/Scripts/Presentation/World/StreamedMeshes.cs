using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Owns the meshes created for a single cell, shell or floor. Register before
    /// adding any children with shared meshes. Collision uses separate primitives.
    /// </summary>
    public sealed class StreamedMeshes : MonoBehaviour
    {
        private Mesh[] _meshes;

        /// <summary>Makes <paramref name="root"/> the owner of its meshes; <paramref name="kept"/> stay readable, all others leave main memory.</summary>
        public static void TakeOwnership(GameObject root, params Mesh[] kept)
        {
            var filters = root.GetComponentsInChildren<MeshFilter>(true);
            if (filters.Length == 0) return;
            var owner = root.AddComponent<StreamedMeshes>();
            owner._meshes = new Mesh[filters.Length];
            for (int i = 0; i < filters.Length; i++)
            {
                Mesh mesh = filters[i].sharedMesh;
                owner._meshes[i] = mesh;
                if (mesh != null && mesh.isReadable && System.Array.IndexOf(kept, mesh) < 0) mesh.UploadMeshData(true);
            }
        }

        private void OnDestroy()
        {
            if (_meshes == null) return;
            foreach (Mesh mesh in _meshes)
                if (mesh != null) Destroy(mesh);
            _meshes = null;
        }
    }
}
