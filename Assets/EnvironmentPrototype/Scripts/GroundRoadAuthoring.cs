using UnityEngine;
using UnityEngine.Splines;

namespace ChainRush.EnvironmentPrototype
{
    // working model: metric tiling for ground and spline road in an isolated art scene.
    [DisallowMultipleComponent]
    public sealed class GroundRoadAuthoring : MonoBehaviour
    {
        [Header("Земля")]
        [Tooltip("Ширина и глубина поля в метрах.")]
        public Vector2 size = new Vector2(28f, 44f);
        [Range(16, 128)] public int meshResolution = 64;
        [Range(0f, 0.3f)] public float relief = 0.035f;
        public Texture2D groundTile;
        [Tooltip("Размер одного повтора текстуры земли в метрах.")]
        [Min(0.1f)] public float groundTileSize = 4f;
        public Color groundTint = Color.white;
        public int seed = 41;

        [Header("Дорога")]
        public SplineContainer road;
        [Range(0.5f, 6f)] public float roadWidth = 2.7f;
        [Tooltip("Множитель ширины от начала до конца дороги.")]
        public AnimationCurve widthAlongRoad = AnimationCurve.Linear(0, 1, 1, 1);
        public Texture2D roadTile;
        [Tooltip("Длина одного повтора текстуры вдоль дороги в метрах.")]
        [Min(0.1f)] public float roadTileLength = 3f;
        [Tooltip("Ширина одного повтора текстуры поперёк дороги в метрах.")]
        [Min(0.1f)] public float roadTileWidth = 3f;
        public Color roadTint = Color.white;
        [Tooltip("Расстояние между сечениями меша дороги в метрах.")]
        [Range(0.05f, 0.5f)] public float roadSampleSpacing = 0.12f;
        [Range(0.01f, 0.8f)] public float edgeSoftness = 0.035f;
        [Range(0f, 0.6f)] public float edgeIrregularity = 0.14f;

        [Header("Сохранённый результат")]
        public MeshFilter groundMesh;
        public MeshRenderer groundRenderer;
        public MeshCollider groundCollider;
        public MeshFilter roadMesh;
        public MeshRenderer roadRenderer;
    }
}
