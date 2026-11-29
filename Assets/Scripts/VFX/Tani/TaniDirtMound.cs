using UnityEngine;

// กองดินนูนขึ้นตรงจุดที่ตานีมุด / โผล่ แล้วค่อยยุบหาย
// กลืนกับ terrain: ใช้ texture ของ terrain layer ที่เด่นสุดตรงนั้น (ขนาดลายเท่ากัน) วางตามความชันพื้น และขอบจมใต้พื้นนิดนึงกันรอยต่อ
// Dome = เนินโค้งลูกเดียว (ตานี) / Crater = ขอบดินแตกเป็นวง ตรงกลางยุบ เหมือนมีอะไรตะกุยขึ้นมา (ผีกะที่ถูกเรียก)
public class TaniDirtMound : MonoBehaviour
{
    public enum MoundShape
    {
        Dome,
        Crater
    }

    [Tooltip("วัสดุ Lit แม่แบบ — texture จะถูกเปลี่ยนเป็นของ terrain ตอนเล่น (ไม่เจอ terrain ใช้ texture ในวัสดุนี้)")]
    [SerializeField] private Material _material;

    [SerializeField] private MoundShape _shape = MoundShape.Dome;
    [SerializeField, Min(0.2f)] private float _radius = 1.1f;
    [SerializeField, Min(0f)] private float _height = 0.25f;

    [Tooltip("ความขรุขระ 0 = โดมเรียบ")]
    [SerializeField, Range(0f, 1f)] private float _roughness = 0.4f;

    [SerializeField, Min(0.01f)] private float _riseTime = 0.18f;
    [SerializeField, Min(0f)] private float _holdTime = 2.2f;
    [SerializeField, Min(0.01f)] private float _sinkTime = 0.9f;

    private const int Rings = 12;
    private const int Segments = 36;
    private const float EdgeSink = 0.05f;

    private Mesh _mesh;
    private Material _instance;
    private Vector3[] _ground;
    private float[] _lift;
    private Vector3[] _vertices;
    private float _startTime;
    private Vector2 _tileSize = new Vector2(2f, 2f);
    private Vector2 _tileOffset;

    private void Start()
    {
        if (_material == null)
        {
            enabled = false;
            return;
        }

        Terrain terrain = FindTerrain(transform.position);
        _instance = new Material(_material);
        if (terrain != null)
            MatchTerrainLayer(terrain);

        BuildMesh(terrain);

        var go = new GameObject("Dirt Mound");
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = _mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = _instance;

        _startTime = Time.time;
        Apply(0f);
    }

    private void Update()
    {
        float t = Time.time - _startTime;
        float k;
        if (t < _riseTime)
            k = 1f - Mathf.Pow(1f - t / _riseTime, 3f);
        else if (t < _riseTime + _holdTime)
            k = 1f;
        else
            k = 1f - Mathf.SmoothStep(0f, 1f, (t - _riseTime - _holdTime) / _sinkTime);

        Apply(k);
        if (t >= _riseTime + _holdTime + _sinkTime)
            enabled = false;
    }

    private void OnDestroy()
    {
        if (_mesh != null) Destroy(_mesh);
        if (_instance != null) Destroy(_instance);
    }

    private void Apply(float k)
    {
        if (_mesh == null)
            return;
        for (int i = 0; i < _vertices.Length; i++)
            _vertices[i] = _ground[i] + Vector3.up * (_lift[i] * k);
        _mesh.vertices = _vertices;
        _mesh.RecalculateNormals();
        _mesh.RecalculateBounds();
    }

    private void BuildMesh(Terrain terrain)
    {
        int count = (Rings + 1) * Segments;
        _ground = new Vector3[count];
        _lift = new float[count];
        _vertices = new Vector3[count];
        var uv = new Vector2[count];
        Vector3 origin = transform.position;
        float seed = Random.Range(0f, 100f);

        for (int r = 0; r <= Rings; r++)
        {
            float t = (float)r / Rings;
            float dome = Mathf.Pow((Mathf.Cos(t * Mathf.PI) + 1f) * 0.5f, 1.3f);
            for (int s = 0; s < Segments; s++)
            {
                float angle = s * Mathf.PI * 2f / Segments;
                float profile = dome;
                float sink = r == Rings ? EdgeSink : 0f;
                if (_shape == MoundShape.Crater)
                {
                    // ขอบดินนูนเป็นวง แตกเป็นช่วง ๆ / ตรงกลางกับขอบนอกจมใต้พื้น เหลือเห็นแต่วงดิน
                    float rim = Mathf.Exp(-Mathf.Pow((t - 0.62f) / 0.2f, 2f));
                    float broken = Mathf.InverseLerp(0.2f, 0.65f, Mathf.PerlinNoise(seed + 7f + Mathf.Cos(angle) * 2.5f, seed + 7f + Mathf.Sin(angle) * 2.5f));
                    rim *= Mathf.Lerp(1f, Mathf.SmoothStep(0f, 1f, broken), _roughness);
                    profile = rim;
                    sink = EdgeSink * 2f * (1f - rim);
                }

                float edge = 1f + _roughness * 0.3f * (Mathf.PerlinNoise(seed + Mathf.Cos(angle) * 1.5f, seed + Mathf.Sin(angle) * 1.5f) - 0.5f);
                Vector3 offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (_radius * edge * t);
                Vector3 world = origin + offset;

                float bump = 1f + _roughness * (Mathf.PerlinNoise(seed + world.x * 1.7f, seed + world.z * 1.7f) - 0.5f) * 1.6f;
                int i = r * Segments + s;
                _ground[i] = new Vector3(offset.x, GroundY(terrain, world) - origin.y - sink, offset.z);
                _lift[i] = r == Rings ? 0f : _height * profile * bump;
                uv[i] = new Vector2((world.x + _tileOffset.x) / _tileSize.x, (world.z + _tileOffset.y) / _tileSize.y);
            }
        }

        var triangles = new int[Rings * Segments * 6];
        int n = 0;
        for (int r = 0; r < Rings; r++)
        {
            for (int s = 0; s < Segments; s++)
            {
                int a = r * Segments + s;
                int b = r * Segments + (s + 1) % Segments;
                int c = (r + 1) * Segments + s;
                int d = (r + 1) * Segments + (s + 1) % Segments;
                triangles[n++] = a; triangles[n++] = d; triangles[n++] = c;
                triangles[n++] = a; triangles[n++] = b; triangles[n++] = d;
            }
        }

        _mesh = new Mesh { name = "Tani Dirt Mound" };
        _mesh.MarkDynamic();
        _mesh.vertices = _ground;
        _mesh.uv = uv;
        _mesh.triangles = triangles;
        _mesh.RecalculateNormals();
        _mesh.RecalculateTangents();
    }

    private float GroundY(Terrain terrain, Vector3 world)
    {
        return terrain != null ? terrain.SampleHeight(world) + terrain.GetPosition().y : transform.position.y;
    }

    private void MatchTerrainLayer(Terrain terrain)
    {
        TerrainData data = terrain.terrainData;
        TerrainLayer[] layers = data.terrainLayers;
        if (layers == null || layers.Length == 0)
            return;

        Vector3 local = transform.position - terrain.GetPosition();
        int x = Mathf.Clamp((int)(local.x / data.size.x * data.alphamapWidth), 0, data.alphamapWidth - 1);
        int z = Mathf.Clamp((int)(local.z / data.size.z * data.alphamapHeight), 0, data.alphamapHeight - 1);
        float[,,] weights = data.GetAlphamaps(x, z, 1, 1);

        int best = 0;
        for (int i = 1; i < layers.Length && i < weights.GetLength(2); i++)
            if (weights[0, 0, i] > weights[0, 0, best]) best = i;

        TerrainLayer layer = layers[best];
        if (layer == null || layer.diffuseTexture == null)
            return;

        _instance.SetTexture("_BaseColorMap", layer.diffuseTexture);
        if (layer.normalMapTexture != null)
        {
            _instance.SetTexture("_NormalMap", layer.normalMapTexture);
            _instance.SetFloat("_NormalScale", layer.normalScale);
        }
        Vector4 tint = layer.diffuseRemapMax;
        _instance.SetColor("_BaseColor", new Color(tint.x, tint.y, tint.z, 1f));
        _instance.SetFloat("_Smoothness", layer.smoothness);
        _tileSize = new Vector2(Mathf.Max(0.01f, layer.tileSize.x), Mathf.Max(0.01f, layer.tileSize.y));
        _tileOffset = layer.tileOffset;
    }

    private static Terrain FindTerrain(Vector3 position)
    {
        foreach (Terrain terrain in Terrain.activeTerrains)
        {
            Vector3 origin = terrain.GetPosition();
            Vector3 size = terrain.terrainData.size;
            if (position.x >= origin.x && position.x <= origin.x + size.x &&
                position.z >= origin.z && position.z <= origin.z + size.z)
                return terrain;
        }
        return null;
    }
}
