using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ParticleSim
{
    [DisallowMultipleComponent]
    [AddComponentMenu("ParticleSim/Particle Renderer 2D")]
    public sealed class ParticleRenderer2D : MonoBehaviour
    {
        [Header("Referências")]
        [Tooltip("Referência ao simulador 2D de planetas e buraco negro.")]
        [SerializeField] private ParticleSimulator2D _simulator;

        [Tooltip("Array de texturas para aleatorizar os planetas. Se vazio, utiliza placeholder procedural.")]
        [SerializeField] private Texture2D[] _planetTextures;

        [Tooltip("Array de texturas para aleatorizar o Buraco Negro. Se vazio, utiliza placeholder procedural.")]
        [SerializeField] private Texture2D[] _blackHoleTextures;

        [Tooltip("Shader instanciado compatível com URP para desenhar os planetas e o buraco negro.")]
        [SerializeField] private Shader _instancedShader;

        [Header("Opções de Debug Visual")]
        [Tooltip("Exibir as linhas divisórias da Uniform Grid.")]
        [SerializeField] private bool _showGrid = true;

        [Tooltip("Destacar células ocupadas com mapa de calor de densidade.")]
        [SerializeField] private bool _showOccupiedCells = true;

        [Tooltip("Destacar visualmente os planetas em colisão neste quadro.")]
        [SerializeField] private bool _highlightCollisions = true;

        [Tooltip("Desenhar linhas conectando o planeta selecionado aos seus candidatos vizinhos na grade.")]
        [SerializeField] private bool _showSelectedNeighbors = true;

        [Tooltip("Exibir os círculos do horizonte de eventos e do raio de atração do Buraco Negro.")]
        [SerializeField] private bool _showBlackHoleGizmos = true;

        [Tooltip("Multiplicador visual do disco de acreção em relação ao raio do horizonte de eventos.")]
        [Range(1.5f, 5f)]
        [SerializeField] private float _blackHoleVisualScaleMultiplier = 2.8f;

        private const int BatchSize = 1023;

        private static readonly Vector4[] PlanetPalette =
        {
            new Vector4(0.88f, 0.92f, 1.00f, 1f),
            new Vector4(1.00f, 0.92f, 0.82f, 1f),
            new Vector4(0.84f, 0.96f, 0.94f, 1f),
            new Vector4(0.92f, 0.86f, 1.00f, 1f)
        };

        private Mesh _quadMesh;
        private Texture2D _generatedPlanetTexture;
        private Texture2D _generatedBlackHoleTexture;
        private readonly List<Material> _planetMaterials = new List<Material>();
        private Material _blackHoleMaterial;
        private Material _lineMaterial;
        private int _activeBlackHoleTextureIndex;

        private readonly Matrix4x4[] _matricesBatch = new Matrix4x4[BatchSize];
        private readonly Vector4[] _colorsBatch = new Vector4[BatchSize];
        private readonly Matrix4x4[] _blackHoleMatrix = new Matrix4x4[1];
        private readonly Vector4[] _blackHoleColor = { new Vector4(1f, 1f, 1f, 1f) };
        private MaterialPropertyBlock _planetPropertyBlock;
        private MaterialPropertyBlock _blackHolePropertyBlock;

        public bool ShowGrid { get => _showGrid; set => _showGrid = value; }
        public bool ShowOccupiedCells { get => _showOccupiedCells; set => _showOccupiedCells = value; }
        public bool HighlightCollisions { get => _highlightCollisions; set => _highlightCollisions = value; }
        public bool ShowSelectedNeighbors { get => _showSelectedNeighbors; set => _showSelectedNeighbors = value; }
        public bool ShowBlackHoleGizmos { get => _showBlackHoleGizmos; set => _showBlackHoleGizmos = value; }

        private void Reset()
        {
            TryGetComponent(out _simulator);
            _showGrid = true;
            _showOccupiedCells = true;
            _highlightCollisions = true;
            _showSelectedNeighbors = true;
            _showBlackHoleGizmos = true;
            _blackHoleVisualScaleMultiplier = 2.8f;
        }

        private void OnValidate()
        {
            if (_simulator == null)
            {
                TryGetComponent(out _simulator);
            }
        }

        private void Awake()
        {
            if (_simulator == null)
            {
                TryGetComponent(out _simulator);
            }

            _quadMesh = CreateQuadMesh();
            _planetPropertyBlock = new MaterialPropertyBlock();
            _blackHolePropertyBlock = new MaterialPropertyBlock();

            _generatedPlanetTexture = CreateProceduralPlanetTexture(64);
            _generatedBlackHoleTexture = CreateProceduralBlackHoleTexture(128);

            Shader shader = _instancedShader != null ? _instancedShader : Shader.Find("ParticleSim/ParticleInstanced");
            if (shader != null)
            {
                RebuildPlanetMaterials(shader);
                _blackHoleMaterial = new Material(shader) { enableInstancing = true };
                SelectRandomBlackHoleTexture();
            }

            Shader lineShader = Shader.Find("Hidden/Internal-Colored");
            if (lineShader != null)
            {
                _lineMaterial = new Material(lineShader)
                {
                    hideFlags = HideFlags.HideAndDontSave
                };
                _lineMaterial.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                _lineMaterial.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                _lineMaterial.SetInt("_Cull", (int)CullMode.Off);
                _lineMaterial.SetInt("_ZWrite", 0);
            }
        }

        public void SelectRandomBlackHoleTexture()
        {
            if (_blackHoleMaterial == null)
            {
                return;
            }

            if (_blackHoleTextures != null && _blackHoleTextures.Length > 0)
            {
                _activeBlackHoleTextureIndex = Random.Range(0, _blackHoleTextures.Length);
                Texture2D tex = _blackHoleTextures[_activeBlackHoleTextureIndex];
                _blackHoleMaterial.SetTexture("_MainTex", tex != null ? tex : _generatedBlackHoleTexture);
            }
            else
            {
                _blackHoleMaterial.SetTexture("_MainTex", _generatedBlackHoleTexture);
            }
        }

        private void RebuildPlanetMaterials(Shader shader)
        {
            for (int i = 0; i < _planetMaterials.Count; i++)
            {
                if (_planetMaterials[i] != null) Destroy(_planetMaterials[i]);
            }
            _planetMaterials.Clear();

            if (_planetTextures != null && _planetTextures.Length > 0)
            {
                for (int i = 0; i < _planetTextures.Length; i++)
                {
                    Material mat = new Material(shader) { enableInstancing = true };
                    mat.SetTexture("_MainTex", _planetTextures[i] != null ? _planetTextures[i] : _generatedPlanetTexture);
                    _planetMaterials.Add(mat);
                }
            }
            else
            {
                Material mat = new Material(shader) { enableInstancing = true };
                mat.SetTexture("_MainTex", _generatedPlanetTexture);
                _planetMaterials.Add(mat);
            }
        }

        private void OnEnable()
        {
            RenderPipelineManager.endCameraRendering += HandleEndCameraRendering;
        }

        private void OnDisable()
        {
            RenderPipelineManager.endCameraRendering -= HandleEndCameraRendering;
        }

        private void OnDestroy()
        {
            if (_quadMesh != null) Destroy(_quadMesh);
            for (int i = 0; i < _planetMaterials.Count; i++)
            {
                if (_planetMaterials[i] != null) Destroy(_planetMaterials[i]);
            }
            _planetMaterials.Clear();
            if (_blackHoleMaterial != null) Destroy(_blackHoleMaterial);
            if (_lineMaterial != null) Destroy(_lineMaterial);
            if (_generatedPlanetTexture != null) Destroy(_generatedPlanetTexture);
            if (_generatedBlackHoleTexture != null) Destroy(_generatedBlackHoleTexture);
        }

        private void LateUpdate()
        {
            if (_simulator == null || _planetMaterials.Count == 0 || _quadMesh == null)
            {
                return;
            }

            if (_simulator.BlackHoleEnabled && _blackHoleMaterial != null)
            {
                Vector2 bhPos2 = _simulator.BlackHolePosition;
                Vector3 bhPos3 = new Vector3(bhPos2.x, bhPos2.y, -0.03f);
                float bhVisualDiameter = _simulator.BlackHoleCoreRadius * 2f * _blackHoleVisualScaleMultiplier;
                Quaternion bhRot = Quaternion.Euler(0f, 0f, -Time.time * 32f);
                _blackHoleMatrix[0] = Matrix4x4.TRS(bhPos3, bhRot, new Vector3(bhVisualDiameter, bhVisualDiameter, 1f));
                _blackHoleColor[0] = new Vector4(1f, 1f, 1f, 1f);
                _blackHolePropertyBlock.SetVectorArray("_Color", _blackHoleColor);
                Graphics.DrawMeshInstanced(_quadMesh, 0, _blackHoleMaterial, _blackHoleMatrix, 1, _blackHolePropertyBlock);
            }

            ParticleData[] particles = _simulator.Particles;
            int count = Mathf.Min(_simulator.ParticleCount, particles.Length);
            bool[] colliding = _simulator.Engine.ParticleCollidingFlags;
            int selected = _simulator.SelectedParticleIndex;
            float baseDiameter = _simulator.ParticleRadius * 2f;
            int matCount = _planetMaterials.Count;

            for (int m = 0; m < matCount; m++)
            {
                Material mat = _planetMaterials[m];
                int batchCount = 0;

                for (int i = 0; i < count; i++)
                {
                    if ((particles[i].planetPaletteIndex % matCount) != m)
                    {
                        continue;
                    }

                    float vScale = particles[i].visualScale > 0.01f ? particles[i].visualScale : 1f;
                    float d = baseDiameter * vScale;
                    Vector3 pos = new Vector3(particles[i].position.x, particles[i].position.y, 0f);
                    _matricesBatch[batchCount] = Matrix4x4.TRS(pos, Quaternion.identity, new Vector3(d, d, 1f));

                    if (i == selected)
                    {
                        _colorsBatch[batchCount] = new Vector4(1f, 0.92f, 0.22f, 1f);
                    }
                    else if (_highlightCollisions && i < colliding.Length && colliding[i])
                    {
                        _colorsBatch[batchCount] = new Vector4(1f, 0.34f, 0.28f, 1f);
                    }
                    else
                    {
                        _colorsBatch[batchCount] = PlanetPalette[particles[i].planetPaletteIndex & 3];
                    }

                    batchCount++;

                    if (batchCount == BatchSize)
                    {
                        _planetPropertyBlock.SetVectorArray("_Color", _colorsBatch);
                        Graphics.DrawMeshInstanced(_quadMesh, 0, mat, _matricesBatch, batchCount, _planetPropertyBlock);
                        batchCount = 0;
                    }
                }

                if (batchCount > 0)
                {
                    _planetPropertyBlock.SetVectorArray("_Color", _colorsBatch);
                    Graphics.DrawMeshInstanced(_quadMesh, 0, mat, _matricesBatch, batchCount, _planetPropertyBlock);
                }
            }
        }

        private void HandleEndCameraRendering(ScriptableRenderContext context, Camera cam)
        {
            if (_simulator == null || _lineMaterial == null || cam.cameraType != CameraType.Game)
            {
                return;
            }

            GL.PushMatrix();
            _lineMaterial.SetPass(0);
            GL.LoadProjectionMatrix(cam.projectionMatrix);
            GL.modelview = cam.worldToCameraMatrix;

            UniformGrid2D grid = _simulator.Engine.Grid;
            Vector2 min = _simulator.BoundsMin;
            Vector2 size = _simulator.BoundsSize;

            if (_showOccupiedCells && _simulator.ActiveCollisionMode != CollisionMode.BruteForceCpu && grid.TotalCells > 0)
            {
                DrawOccupiedCellsHeatmap(grid);
            }

            if (_showGrid && _simulator.ActiveCollisionMode != CollisionMode.BruteForceCpu && grid.TotalCells > 0)
            {
                DrawGridLines(grid);
            }

            DrawBoundsOutline(min, size);

            if (_showBlackHoleGizmos && _simulator.BlackHoleEnabled)
            {
                DrawCircle(_simulator.BlackHolePosition, _simulator.BlackHoleCoreRadius, 48, new Color(1f, 0.55f, 0.18f, 0.85f));
                DrawCircle(_simulator.BlackHolePosition, _simulator.BlackHolePullRadius, 72, new Color(0.45f, 0.68f, 1f, 0.28f));
            }

            if (_showSelectedNeighbors && _simulator.SelectedParticleIndex >= 0 && _simulator.SelectedParticleIndex < _simulator.ParticleCount)
            {
                DrawSelectedNeighborhood(grid, _simulator.SelectedParticleIndex);
            }

            GL.PopMatrix();
        }

        private static void DrawOccupiedCellsHeatmap(UniformGrid2D grid)
        {
            GL.Begin(GL.QUADS);

            int[] counts = grid.CellCounts;
            int cols = grid.Cols;
            int rows = grid.Rows;
            float cs = grid.CellSize;
            Vector2 origin = grid.BoundsMin;

            for (int y = 0; y < rows; y++)
            {
                for (int x = 0; x < cols; x++)
                {
                    int cellCount = counts[y * cols + x];
                    if (cellCount <= 0)
                    {
                        continue;
                    }

                    float heat = Mathf.Clamp01((cellCount - 1) / 24f);
                    Color cellColor = heat < 0.5f
                        ? Color.Lerp(new Color(0.32f, 0.50f, 0.72f, 0.13f), new Color(0.92f, 0.62f, 0.18f, 0.28f), heat * 2f)
                        : Color.Lerp(new Color(0.92f, 0.62f, 0.18f, 0.28f), new Color(0.96f, 0.20f, 0.28f, 0.46f), (heat - 0.5f) * 2f);

                    GL.Color(cellColor);

                    float x0 = origin.x + x * cs;
                    float y0 = origin.y + y * cs;
                    float x1 = x0 + cs;
                    float y1 = y0 + cs;

                    GL.Vertex3(x0, y0, 0.05f);
                    GL.Vertex3(x1, y0, 0.05f);
                    GL.Vertex3(x1, y1, 0.05f);
                    GL.Vertex3(x0, y1, 0.05f);
                }
            }

            GL.End();
        }

        private static void DrawGridLines(UniformGrid2D grid)
        {
            GL.Begin(GL.LINES);
            GL.Color(new Color(0.5f, 0.53f, 0.58f, 0.20f));

            float cs = grid.CellSize;
            Vector2 origin = grid.BoundsMin;
            float maxX = origin.x + grid.Cols * cs;
            float maxY = origin.y + grid.Rows * cs;

            for (int x = 0; x <= grid.Cols; x++)
            {
                float px = origin.x + x * cs;
                GL.Vertex3(px, origin.y, 0.04f);
                GL.Vertex3(px, maxY, 0.04f);
            }

            for (int y = 0; y <= grid.Rows; y++)
            {
                float py = origin.y + y * cs;
                GL.Vertex3(origin.x, py, 0.04f);
                GL.Vertex3(maxX, py, 0.04f);
            }

            GL.End();
        }

        private static void DrawBoundsOutline(Vector2 min, Vector2 size)
        {
            GL.Begin(GL.LINES);
            GL.Color(new Color(0.75f, 0.78f, 0.84f, 0.8f));

            float x0 = min.x;
            float y0 = min.y;
            float x1 = min.x + size.x;
            float y1 = min.y + size.y;

            GL.Vertex3(x0, y0, 0.03f); GL.Vertex3(x1, y0, 0.03f);
            GL.Vertex3(x1, y0, 0.03f); GL.Vertex3(x1, y1, 0.03f);
            GL.Vertex3(x1, y1, 0.03f); GL.Vertex3(x0, y1, 0.03f);
            GL.Vertex3(x0, y1, 0.03f); GL.Vertex3(x0, y0, 0.03f);

            GL.End();
        }

        private static void DrawCircle(Vector2 center, float radius, int segments, Color color)
        {
            GL.Begin(GL.LINES);
            GL.Color(color);

            float step = (Mathf.PI * 2f) / segments;
            Vector2 prev = center + new Vector2(radius, 0f);

            for (int i = 1; i <= segments; i++)
            {
                float angle = i * step;
                Vector2 next = center + new Vector2(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius);
                GL.Vertex3(prev.x, prev.y, -0.04f);
                GL.Vertex3(next.x, next.y, -0.04f);
                prev = next;
            }

            GL.End();
        }

        private void DrawSelectedNeighborhood(UniformGrid2D grid, int selectedIndex)
        {
            ParticleData[] particles = _simulator.Particles;
            Vector2 posA = particles[selectedIndex].position;

            GL.Begin(GL.LINES);
            GL.Color(new Color(0.95f, 0.88f, 0.30f, 0.85f));

            if (_simulator.ActiveCollisionMode != CollisionMode.BruteForceCpu && grid.TotalCells > 0)
            {
                int searchRadius = Mathf.Max(1, Mathf.CeilToInt((2f * _simulator.ParticleRadius) / grid.CellSize));
                grid.GetCellCoords(posA, out int cx, out int cy);
                int minX = Mathf.Max(0, cx - searchRadius);
                int maxX = Mathf.Min(grid.Cols - 1, cx + searchRadius);
                int minY = Mathf.Max(0, cy - searchRadius);
                int maxY = Mathf.Min(grid.Rows - 1, cy + searchRadius);

                for (int ny = minY; ny <= maxY; ny++)
                {
                    for (int nx = minX; nx <= maxX; nx++)
                    {
                        int cellIdx = ny * grid.Cols + nx;
                        int start = grid.CellOffsets[cellIdx];
                        int end = grid.CellOffsets[cellIdx + 1];
                        for (int k = start; k < end; k++)
                        {
                            int j = grid.SortedParticleIndices[k];
                            if (j == selectedIndex)
                            {
                                continue;
                            }
                            Vector2 posB = particles[j].position;
                            GL.Vertex3(posA.x, posA.y, -0.05f);
                            GL.Vertex3(posB.x, posB.y, -0.05f);
                        }
                    }
                }
            }

            GL.End();
        }

        private static Texture2D CreateProceduralPlanetTexture(int resolution)
        {
            Texture2D tex = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            Color[] pixels = new Color[resolution * resolution];
            float half = (resolution - 1) * 0.5f;

            for (int y = 0; y < resolution; y++)
            {
                for (int x = 0; x < resolution; x++)
                {
                    float nx = (x - half) / half;
                    float ny = (y - half) / half;
                    float dist = Mathf.Sqrt(nx * nx + ny * ny);

                    if (dist > 1f)
                    {
                        pixels[y * resolution + x] = Color.clear;
                        continue;
                    }

                    float alpha = Mathf.Clamp01((1f - dist) * 14f);
                    float nz = Mathf.Sqrt(Mathf.Max(0f, 1f - dist * dist));
                    float light = Mathf.Clamp(0.45f + (-nx * 0.32f + ny * 0.35f + nz * 0.45f), 0.35f, 1.05f);
                    float band = 0.94f + 0.06f * Mathf.Sin(ny * 9f);
                    float shade = Mathf.Clamp01(light * band);

                    pixels[y * resolution + x] = new Color(shade, shade, shade, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        private static Texture2D CreateProceduralBlackHoleTexture(int resolution)
        {
            Texture2D tex = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            Color[] pixels = new Color[resolution * resolution];
            float half = (resolution - 1) * 0.5f;

            for (int y = 0; y < resolution; y++)
            {
                for (int x = 0; x < resolution; x++)
                {
                    float nx = (x - half) / half;
                    float ny = (y - half) / half;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);

                    if (r > 1f)
                    {
                        pixels[y * resolution + x] = Color.clear;
                        continue;
                    }

                    if (r < 0.34f)
                    {
                        pixels[y * resolution + x] = new Color(0.01f, 0.01f, 0.02f, 0.98f);
                        continue;
                    }

                    float angle = Mathf.Atan2(ny, nx);
                    float spiral = 0.5f + 0.5f * Mathf.Sin(angle * 3f - r * 12f);

                    float photonRing = Mathf.Exp(-Mathf.Pow((r - 0.38f) / 0.045f, 2f));
                    float accretionDisk = Mathf.Exp(-Mathf.Pow((r - 0.55f) / 0.20f, 2f)) * (0.65f + 0.35f * spiral);
                    float outerGlow = Mathf.Clamp01(1f - r) * 0.28f;

                    Color coreRingColor = new Color(1.0f, 0.78f, 0.38f);
                    Color diskColor = new Color(0.95f, 0.38f, 0.16f);
                    Color haloColor = new Color(0.45f, 0.25f, 0.85f);

                    Color rgb = coreRingColor * photonRing + diskColor * accretionDisk + haloColor * outerGlow;
                    float alpha = Mathf.Clamp01(photonRing * 0.98f + accretionDisk * 0.82f + outerGlow * 0.6f);

                    pixels[y * resolution + x] = new Color(Mathf.Clamp01(rgb.r), Mathf.Clamp01(rgb.g), Mathf.Clamp01(rgb.b), alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        private static Mesh CreateQuadMesh()
        {
            Mesh mesh = new Mesh();
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3(0.5f, -0.5f, 0f),
                new Vector3(0.5f, 0.5f, 0f),
                new Vector3(-0.5f, 0.5f, 0f)
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f)
            };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
