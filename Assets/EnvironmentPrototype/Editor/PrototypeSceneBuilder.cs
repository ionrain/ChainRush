using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Mathematics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Splines;
using Object = UnityEngine.Object;

namespace ChainRush.EnvironmentPrototype.Editor
{
    public static class PrototypeSceneBuilder
    {
        const string Root = GroundRoadBaker.Root;
        public const string ScenePath = Root + "/Scenes/GroundRoadPrototype.unity";

        [Serializable] sealed class SourceManifest { public List<ModelSource> models; }
        [Serializable] sealed class ModelSource
        {
            public string name;
            public string file;
            public List<MaterialSource> materials;
        }
        [Serializable] sealed class MaterialSource
        {
            public string name;
            public string texture;
            public List<float> color;
        }

        [MenuItem("Tools/Environment Prototype/Create Ground and Road Scene %#j")]
        public static void CreateScene()
        {
            if (File.Exists(ScenePath))
                throw new InvalidOperationException("Сцена уже существует. Откройте её, чтобы сохранить ручные правки.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Сохраните текущую сцену перед созданием прототипа.");
            foreach (string folder in new[] { "Scenes", "Prefabs", "Materials", "Lighting", "Generated" })
                Directory.CreateDirectory(Root + "/" + folder);
            AssetDatabase.Refresh();
            var manifest = JsonUtility.FromJson<SourceManifest>(File.ReadAllText(Root + "/Models/SourceManifest.json"));
            var prefabs = new Dictionary<string, GameObject>();
            foreach (var source in manifest.models) prefabs.Add(source.name, CreateDisplayPrefab(source));
            int rendererIndex = CreateLightingAssets();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            scene.name = "GroundRoadPrototype";
            var environment = new GameObject("Environment — ground and road settings");
            var data = environment.AddComponent<GroundRoadAuthoring>();
            var surface = new GameObject("Ground surface", typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
            surface.transform.SetParent(environment.transform, false);
            data.groundMesh = surface.GetComponent<MeshFilter>();
            data.groundRenderer = surface.GetComponent<MeshRenderer>();
            data.groundCollider = surface.GetComponent<MeshCollider>();
            data.groundRenderer.receiveShadows = true;
            data.groundRenderer.shadowCastingMode = ShadowCastingMode.Off;
            var roadSurface = new GameObject("Road surface", typeof(MeshFilter), typeof(MeshRenderer));
            roadSurface.transform.SetParent(environment.transform, false);
            data.roadMesh = roadSurface.GetComponent<MeshFilter>();
            data.roadRenderer = roadSurface.GetComponent<MeshRenderer>();
            data.groundTile = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Textures/GrassTile_v01.png");
            data.roadTile = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Textures/DirtTile_v01.png");
            var road = new GameObject("Road — edit spline points", typeof(SplineContainer));
            road.transform.SetParent(environment.transform, false);
            data.road = road.GetComponent<SplineContainer>();
            var spline = new Spline();
            foreach (var point in new[] { new float3(-14, 0, 0), new float3(-8, 0, 0),
                new float3(-3, 0, -.4f), new float3(2, 0, .55f), new float3(7, 0, .9f),
                new float3(11, 0, .35f), new float3(15, 0, 1.25f) })
                spline.Add(point, TangentMode.AutoSmooth);
            data.road.Spline = spline;
            data.widthAlongRoad = new AnimationCurve(new Keyframe(0, 1.08f), new Keyframe(.3f, 1.05f),
                new Keyframe(.65f, .88f), new Keyframe(1, 1.04f));
            GroundRoadBaker.Bake(data);

            var fort = new GameObject("Fortress").transform;
            Place(prefabs["Tower"], fort, "North tower", new Vector3(-10.3f, 0, 7), 4.7f, 90, data);
            Place(prefabs["Tower"], fort, "South tower", new Vector3(-10.3f, 0, -7), 4.7f, 90, data);
            Place(prefabs["Wall"], fort, "North wall span", new Vector3(-10.4f, 0, 3.9f), 2.8f, 90, data);
            Place(prefabs["Wall"], fort, "South wall span", new Vector3(-10.4f, 0, -3.9f), 2.8f, 90, data);
            var gate = Place(prefabs["Gate"], fort, "Gate and hero platform", new Vector3(-9.9f, 0, 0), 3.5f, 90, data);
            var buildings = new GameObject("Unit buildings").transform;
            Place(prefabs["SwordsmenBarracks"], buildings, "Swordsmen barracks", new Vector3(-6, 0, 3.6f), 2.45f, 110, data);
            Place(prefabs["ArchersTent"], buildings, "Archers tent", new Vector3(-5.8f, 0, -4.1f), 2.3f, 110, data);

            var units = new GameObject("Display units — static Idle pose").transform;
            var hero = Place(prefabs["Hero"], units, "Hero on gate platform", new Vector3(-9.7f, 0, 0), 1.2f, 95, data);
            float floor = gate.transform.position.y + 2.63f;
            var ray = new Ray(new Vector3(-9.7f, 10, 0), Vector3.down);
            foreach (var filter in gate.GetComponentsInChildren<MeshFilter>())
            {
                var collider = filter.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh = filter.sharedMesh;
                if (collider.Raycast(ray, out var hit, 20)) floor = hit.point.y;
                Object.DestroyImmediate(collider);
            }
            hero.transform.position = new Vector3(-9.7f, floor + .015f, 0);
            Place(prefabs["Swordsman"], units, "Swordsman 01", new Vector3(-3.7f, 0, 2.7f), .95f, 100, data);
            Place(prefabs["Swordsman"], units, "Swordsman 02", new Vector3(-2.3f, 0, 3.7f), .95f, 90, data);
            Place(prefabs["Swordsman"], units, "Swordsman 03", new Vector3(-2.1f, 0, 2.1f), .95f, 85, data);
            Place(prefabs["Archer"], units, "Archer 01", new Vector3(-3.6f, 0, -3.4f), .95f, 95, data);
            Place(prefabs["Archer"], units, "Archer 02", new Vector3(-2.1f, 0, -4.4f), .95f, 100, data);
            Place(prefabs["Archer"], units, "Archer 03", new Vector3(-2f, 0, -2.8f), .95f, 85, data);

            var lighting = new GameObject("Lighting");
            var sun = new GameObject("Sun", typeof(Light));
            sun.transform.SetParent(lighting.transform, false);
            sun.transform.rotation = Quaternion.Euler(48, -35, 0);
            var light = sun.GetComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, .92f, .79f);
            light.intensity = 1.15f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = .65f;
            light.shadowBias = .035f;
            light.shadowNormalBias = .2f;
            RenderSettings.sun = light;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.55f, .63f, .7f);
            RenderSettings.ambientEquatorColor = new Color(.45f, .48f, .36f);
            RenderSettings.ambientGroundColor = new Color(.27f, .24f, .18f);
            RenderSettings.skybox = null;
            RenderSettings.fog = false;

            var cameraObject = new GameObject("Prototype camera", typeof(Camera), typeof(UniversalAdditionalCameraData));
            cameraObject.tag = "MainCamera";
            var camera = cameraObject.GetComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 11.6f;
            camera.nearClipPlane = .1f; camera.farClipPlane = 100;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.20f, .24f, .16f);
            camera.allowHDR = true;
            cameraObject.transform.rotation = Quaternion.Euler(45, 0, 0);
            cameraObject.transform.position = new Vector3(-.2f, 0, 3f) - cameraObject.transform.forward * 35f;
            var cameraData = cameraObject.GetComponent<UniversalAdditionalCameraData>();
            cameraData.SetRenderer(rendererIndex);
            cameraData.renderPostProcessing = false;
            cameraData.renderShadows = true;
            cameraData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = environment;
            var view = SceneView.lastActiveSceneView;
            if (view != null)
            {
                view.in2DMode = false;
                view.LookAt(new Vector3(-1f, 0, 0), cameraObject.transform.rotation, 17, true, true);
            }
            Debug.Log("Environment prototype created: " + ScenePath);
        }

        static GameObject CreateDisplayPrefab(ModelSource source)
        {
            string path = Root + "/" + source.file;
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            importer.importAnimation = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.isReadable = true;
            importer.importCameras = false; importer.importLights = false;
            importer.SaveAndReimport();
            var materials = new Dictionary<string, Material>();
            foreach (var description in source.materials)
            {
                var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = description.name };
                if (!string.IsNullOrEmpty(description.texture))
                {
                    string texturePath = Root + "/" + description.texture;
                    var textureImporter = (TextureImporter)AssetImporter.GetAtPath(texturePath);
                    textureImporter.textureType = TextureImporterType.Default;
                    textureImporter.sRGBTexture = true;
                    textureImporter.maxTextureSize = 1024;
                    textureImporter.mipmapEnabled = true;
                    textureImporter.SaveAndReimport();
                    material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath));
                    material.SetColor("_BaseColor", Color.white);
                }
                else material.SetColor("_BaseColor", new Color(description.color[0], description.color[1], description.color[2], description.color[3]));
                material.SetFloat("_Metallic", 0);
                material.SetFloat("_Smoothness", .08f);
                material.SetFloat("_Cull", (float)CullMode.Off);
                material.SetFloat("_SpecularHighlights", 0);
                material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                AssetDatabase.CreateAsset(material, Root + "/Materials/" + description.name + ".mat");
                materials.Add(description.name, material);
            }
            var root = new GameObject(source.name);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            model.transform.SetParent(root.transform, false);
            model.name = "Model";
            foreach (var renderer in model.GetComponentsInChildren<Renderer>())
            {
                renderer.sharedMaterials = renderer.sharedMaterials.Select(m => materials[m.name]).ToArray();
                renderer.shadowCastingMode = ShadowCastingMode.On;
                renderer.receiveShadows = true;
            }
            var bounds = BoundsOf(root);
            float inverseHeight = 1f / bounds.size.y;
            model.transform.localScale *= inverseHeight;
            bounds = BoundsOf(root);
            model.transform.position -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, Root + "/Prefabs/" + source.name + ".prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        static GameObject Place(GameObject prefab, Transform parent, string name, Vector3 position,
            float height, float yaw, GroundRoadAuthoring surface)
        {
            var obj = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            obj.name = name;
            obj.transform.SetParent(parent, false);
            position.y += GroundRoadBaker.Height(surface, new Vector2(position.x, position.z));
            obj.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
            obj.transform.localScale = Vector3.one * height;
            return obj;
        }

        static Bounds BoundsOf(GameObject obj)
        {
            var renderers = obj.GetComponentsInChildren<Renderer>();
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers.Skip(1)) bounds.Encapsulate(renderer.bounds);
            return bounds;
        }

        static int CreateLightingAssets()
        {
            var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
            renderer.name = "Prototype Forward Renderer";
            AssetDatabase.CreateAsset(renderer, Root + "/Lighting/PrototypeRenderer.asset");
            var pipeline = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
            var properties = new SerializedObject(pipeline);
            var renderers = properties.FindProperty("m_RendererDataList");
            int index = renderers.arraySize;
            renderers.InsertArrayElementAtIndex(index);
            renderers.GetArrayElementAtIndex(index).objectReferenceValue = renderer;
            properties.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pipeline);
            return index;
        }
    }
}
