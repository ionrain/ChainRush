using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChainRush.EnvironmentPrototype.Editor
{
    // working model: meshes carry metric UVs; materials sample repeating tiles.
    public static class GroundRoadBaker
    {
        internal const string Root = "Assets/EnvironmentPrototype";
        internal const string Generated = Root + "/Generated";

        struct PathSample
        {
            public Vector2 point;
            public float distance;
            public PathSample(Vector2 point, float distance) { this.point = point; this.distance = distance; }
        }

        public static void Bake(GroundRoadAuthoring data)
        {
            if (!data.road || data.road.Spline.Count < 2)
                throw new InvalidOperationException("Для дороги нужны как минимум две точки кривой.");
            if (data.size.x <= 0 || data.size.y <= 0 || data.meshResolution < 2 ||
                data.groundTileSize <= 0 || data.roadTileLength <= 0 || data.roadTileWidth <= 0 ||
                data.roadSampleSpacing <= 0 || data.roadWidth <= 0)
                throw new InvalidOperationException("Размеры поля, дороги и тайлов должны быть положительными.");
            if (!data.groundMesh || !data.groundRenderer || !data.groundCollider || !data.roadMesh || !data.roadRenderer)
                throw new InvalidOperationException("Назначьте отдельные поверхности земли и дороги.");
            if (!data.groundTile || !data.roadTile)
                throw new InvalidOperationException("Назначьте повторяющиеся текстуры земли и дороги.");
            Directory.CreateDirectory(Generated);
            BuildGround(data);
            BuildRoad(data);
            data.groundRenderer.sharedMaterial = SurfaceMaterial(data, false);
            data.roadRenderer.sharedMaterial = SurfaceMaterial(data, true);
            data.groundRenderer.shadowCastingMode = ShadowCastingMode.Off;
            data.roadRenderer.shadowCastingMode = ShadowCastingMode.Off;
            data.groundRenderer.receiveShadows = data.roadRenderer.receiveShadows = true;
            EditorUtility.SetDirty(data);
            EditorSceneManager.MarkSceneDirty(data.gameObject.scene);
            AssetDatabase.SaveAssets();
            SceneView.RepaintAll();
        }

        static void BuildGround(GroundRoadAuthoring data)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uv = new List<Vector2>();
            var colors = new List<Color>();
            var indices = new List<int>();
            int nx = data.meshResolution;
            int nz = Mathf.Max(2, Mathf.RoundToInt(nx * data.size.y / data.size.x));
            for (int z = 0; z <= nz; z++)
            for (int x = 0; x <= nx; x++)
            {
                var p = new Vector2(((float)x / nx - .5f) * data.size.x,
                    ((float)z / nz - .5f) * data.size.y);
                vertices.Add(new Vector3(p.x, Height(data, p), p.y));
                normals.Add(Normal(data, p));
                uv.Add(p); // metres, independent of field dimensions
                colors.Add(Color.black);
            }
            for (int z = 0; z < nz; z++)
            for (int x = 0; x < nx; x++)
            {
                int a = z * (nx + 1) + x, b = a + nx + 1;
                indices.Add(a); indices.Add(b); indices.Add(a + 1);
                indices.Add(a + 1); indices.Add(b); indices.Add(b + 1);
            }
            var mesh = MeshAsset("GroundMesh");
            FillMesh(mesh, vertices, normals, uv, uv, colors, indices);
            data.groundMesh.sharedMesh = mesh;
            data.groundCollider.sharedMesh = null;
            data.groundCollider.sharedMesh = mesh;
        }

        static void BuildRoad(GroundRoadAuthoring data)
        {
            var dense = new List<PathSample>();
            int count = Mathf.Max(400, data.road.Spline.Count * 150);
            float length = 0;
            for (int i = 0; i <= count; i++)
            {
                var p3 = data.transform.InverseTransformPoint((Vector3)data.road.EvaluatePosition((float)i / count));
                var p = new Vector2(p3.x, p3.z);
                if (i > 0) length += Vector2.Distance(dense[i - 1].point, p);
                dense.Add(new PathSample(p, length));
            }
            if (length < .001f) throw new InvalidOperationException("Дорога должна иметь ненулевую длину.");
            var path = new List<PathSample>();
            int sections = Mathf.Max(2, Mathf.CeilToInt(length / data.roadSampleSpacing));
            int cursor = 1;
            for (int i = 0; i <= sections; i++)
            {
                float distance = length * i / sections;
                while (cursor < dense.Count - 1 && dense[cursor].distance < distance) cursor++;
                var a = dense[cursor - 1]; var b = dense[cursor];
                float t = Mathf.InverseLerp(a.distance, b.distance, distance);
                path.Add(new PathSample(Vector2.Lerp(a.point, b.point, t), distance));
            }
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var roadUV = new List<Vector2>();
            var groundUV = new List<Vector2>();
            var colors = new List<Color>();
            var indices = new List<int>();
            const int across = 7;
            for (int i = 0; i < path.Count; i++)
            {
                var sample = path[i];
                var tangent = (path[Mathf.Min(i + 1, path.Count - 1)].point -
                    path[Mathf.Max(i - 1, 0)].point).normalized;
                var right = new Vector2(tangent.y, -tangent.x);
                float half = data.roadWidth * Mathf.Max(.05f, data.widthAlongRoad.Evaluate(sample.distance / length)) * .5f;
                float leftEdge = -Mathf.Max(.05f, half + EdgeNoise(sample.distance * 2.7f, data.seed) * data.edgeIrregularity);
                float rightEdge = Mathf.Max(.05f, half + EdgeNoise(sample.distance * 2.7f, data.seed + 37) * data.edgeIrregularity);
                float feather = Mathf.Min(data.edgeSoftness, (rightEdge - leftEdge) * .2f);
                var offsets = new[] { leftEdge, leftEdge + feather * .5f, leftEdge + feather, 0f,
                    rightEdge - feather, rightEdge - feather * .5f, rightEdge };
                for (int k = 0; k < across; k++)
                {
                    var p = sample.point + right * offsets[k];
                    vertices.Add(new Vector3(p.x, Height(data, p) + .012f, p.y));
                    normals.Add(Normal(data, p));
                    roadUV.Add(new Vector2(sample.distance, offsets[k]));
                    groundUV.Add(p);
                    float mask = k == 0 || k == 6 ? 0 : k == 1 || k == 5 ? .5f : 1;
                    colors.Add(new Color(mask, mask, mask, 1));
                }
                if (i == 0) continue;
                for (int k = 0; k < across - 1; k++)
                {
                    int a = (i - 1) * across + k, b = i * across + k;
                    indices.Add(a); indices.Add(b); indices.Add(a + 1);
                    indices.Add(a + 1); indices.Add(b); indices.Add(b + 1);
                }
            }
            var mesh = MeshAsset("RoadMesh");
            FillMesh(mesh, vertices, normals, roadUV, groundUV, colors, indices);
            data.roadMesh.sharedMesh = mesh;
        }

        static Mesh MeshAsset(string name)
        {
            string path = Generated + "/" + name + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!mesh)
            {
                mesh = new Mesh { name = name };
                AssetDatabase.CreateAsset(mesh, path);
            }
            return mesh;
        }

        static void FillMesh(Mesh mesh, List<Vector3> vertices, List<Vector3> normals,
            List<Vector2> uv, List<Vector2> groundUV, List<Color> colors, List<int> indices)
        {
            mesh.Clear();
            mesh.indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(vertices); mesh.SetNormals(normals);
            mesh.SetUVs(0, uv); mesh.SetUVs(1, groundUV); mesh.SetColors(colors);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateBounds(); mesh.RecalculateTangents();
            EditorUtility.SetDirty(mesh);
        }

        static Material SurfaceMaterial(GroundRoadAuthoring data, bool road)
        {
            var shader = Shader.Find("EnvironmentPrototype/Tiled Ground and Road");
            if (!shader) throw new InvalidOperationException("Не импортирован шейдер тайловой поверхности.");
            string path = Generated + (road ? "/RoadTiled.mat" : "/GroundTiled.mat");
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(shader) { name = road ? "Tiled dirt road" : "Tiled grass ground" };
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            material.SetTexture("_GroundMap", data.groundTile);
            material.SetTexture("_RoadMap", data.roadTile);
            material.SetColor("_GroundTint", data.groundTint);
            material.SetColor("_RoadTint", data.roadTint);
            material.SetFloat("_GroundTileSize", data.groundTileSize);
            material.SetFloat("_RoadTileLength", data.roadTileLength);
            material.SetFloat("_RoadTileWidth", data.roadTileWidth);
            material.SetFloat("_RoadLayer", road ? 1 : 0);
            if (road) material.EnableKeyword("_ROAD_LAYER");
            else material.DisableKeyword("_ROAD_LAYER");
            EditorUtility.SetDirty(material);
            return material;
        }

        public static float Height(GroundRoadAuthoring data, Vector2 p) =>
            (Mathf.PerlinNoise(p.x * .16f + data.seed * 1.13f + 100,
                p.y * .16f + data.seed * .79f + 100) - .5f) * data.relief;

        static Vector3 Normal(GroundRoadAuthoring data, Vector2 p)
        {
            const float step = .03f;
            float dx = Height(data, p + Vector2.right * step) - Height(data, p - Vector2.right * step);
            float dz = Height(data, p + Vector2.up * step) - Height(data, p - Vector2.up * step);
            return new Vector3(-dx, step * 2, -dz).normalized;
        }

        static float EdgeNoise(float distance, int seed)
        {
            int i = Mathf.FloorToInt(distance);
            return Mathf.Lerp(Hash(i, seed), Hash(i + 1, seed), distance - i) * 2 - 1;
        }

        static float Hash(int x, int seed)
        {
            unchecked
            {
                uint h = (uint)x * 374761393u + (uint)seed * 1442695041u;
                h = (h ^ (h >> 13)) * 1274126177u;
                return (h ^ (h >> 16)) / (float)uint.MaxValue;
            }
        }
    }
}
