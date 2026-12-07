using System;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;

namespace ParticleSim
{
    [DisallowMultipleComponent]
    [AddComponentMenu("ParticleSim/Particle Simulator 2D")]
    public sealed class ParticleSimulator2D : MonoBehaviour
    {
        [Header("Referências")]
        [Tooltip("Compute Shader responsável pela detecção paralela de colisões na GPU.")]
        [SerializeField] private ComputeShader _collisionComputeShader;

        [Tooltip("Câmera ortográfica principal usada para converter posição do cursor para o mundo 2D.")]
        [SerializeField] private Camera _mainCamera;

        [Header("Input System")]
        [Tooltip("Action de posição do ponteiro (Point) em pixels na tela.")]
        [SerializeField] private InputActionReference _pointAction;

        [Tooltip("Action de clique primário (Click) para selecionar planetas ou arrastar o Buraco Negro.")]
        [SerializeField] private InputActionReference _clickAction;

        [Tooltip("Action de clique secundário (RightClick) para posicionar e arrastar o Buraco Negro.")]
        [SerializeField] private InputActionReference _rightClickAction;

        [Header("Configuração da Simulação e Planetas")]
        [Tooltip("Quantidade total de planetas em órbita na simulação (unidades).")]
        [Range(10, 20000)]
        [SerializeField] private int _particleCount = 1500;

        [Tooltip("Raio físico uniforme de todos os planetas (metros/unidades de mundo).")]
        [Range(0.05f, 0.80f)]
        [SerializeField] private float _particleRadius = 0.22f;

        [Tooltip("Multiplicador da largura da célula da Uniform Grid em relação ao raio (2 = 2r, 3 = 3r, 4 = 4r).")]
        [Range(2f, 6f)]
        [SerializeField] private float _cellRadiusMultiplier = 2f;

        [Tooltip("Estratégia ativa de detecção de colisões.")]
        [SerializeField] private CollisionMode _collisionMode = CollisionMode.UniformGridGpu;

        [Tooltip("Padrão de distribuição espacial inicial dos planetas.")]
        [SerializeField] private DistributionMode _distributionMode = DistributionMode.BlackHoleCollapse;

        [Tooltip("Dimensões da área bidimensional de simulação (largura x altura em metros).")]
        [SerializeField] private Vector2 _boundsSize = new Vector2(40f, 24f);

        [Tooltip("Velocidade linear base inicial dos planetas (metros por segundo).")]
        [Range(0f, 20f)]
        [SerializeField] private float _baseSpeed = 4.5f;

        [Tooltip("Coeficiente de restituição elástica nas colisões entre planetas (0.05 = inelástico, 1 = elástico).")]
        [Range(0.05f, 1f)]
        [SerializeField] private float _planetRestitution = 0.60f;

        [Tooltip("Multiplicador de velocidade temporal da simulação (0.1x câmera lenta até 3x acelerado).")]
        [Range(0.1f, 3f)]
        [SerializeField] private float _simulationSpeed = 1f;

        [Header("Parâmetros do Buraco Negro")]
        [Tooltip("Ativa ou desativa o campo gravitacional do Buraco Negro.")]
        [SerializeField] private bool _blackHoleEnabled = true;

        [Tooltip("Posição atual do centro do Buraco Negro no plano 2D (metros).")]
        [SerializeField] private Vector2 _blackHolePosition = Vector2.zero;

        [FormerlySerializedAs("_gorillaAttraction")]
        [Tooltip("Intensidade da aceleração gravitacional exercida pelo Buraco Negro (m/s²).")]
        [Range(0f, 150f)]
        [SerializeField] private float _blackHoleGravity = 32f;

        [Tooltip("Velocidade tangencial orbital induzida ao redor do Buraco Negro (m/s).")]
        [Range(0f, 25f)]
        [SerializeField] private float _orbitalSpinStrength = 6.5f;

        [Tooltip("Taxa de amortecimento orbital por segundo que faz os planetas espiralarem para o centro (1/s).")]
        [Range(0f, 3f)]
        [SerializeField] private float _orbitalDamping = 0.35f;

        [Tooltip("Raio do horizonte de eventos / núcleo central do Buraco Negro (metros).")]
        [Range(0.3f, 6f)]
        [SerializeField] private float _blackHoleCoreRadius = 1.1f;

        [Tooltip("Raio máximo de alcance da atração gravitacional do Buraco Negro (metros).")]
        [Range(2f, 55f)]
        [SerializeField] private float _blackHolePullRadius = 28f;

        [Tooltip("Quando ativo, planetas que tocam o horizonte são engolidos e renascem na órbita externa.")]
        [SerializeField] private bool _consumeAndRespawnPlanets;

        [Tooltip("Quando ativo, o clique esquerdo posiciona/arrasta o Buraco Negro em vez de inspecionar planetas.")]
        [SerializeField] private bool _placeBlackHoleWithLeftClick;

        private readonly CollisionEngine _engine = new CollisionEngine();
        private readonly Stopwatch _frameStopwatch = new Stopwatch();

        private ParticleData[] _particles = Array.Empty<ParticleData>();
        private SimulationMetrics _latestMetrics;
        private InputAction _resolvedRightClickAction;
        private int _selectedParticleIndex = -1;
        private int _planetsSwallowedCount;
        private int _planetsInPullRadius;
        private int _planetsInCoreZone;
        private float _averageDistanceToBlackHole;
        private uint _respawnSeed = 1337u;
        private bool _isPaused;
        private bool _isBenchmarkRunning;
        private bool _isPointerOverUi;
        private bool _isDraggingBlackHoleLeft;
        private bool _isDraggingBlackHoleRight;

        public event Action<SimulationMetrics> OnMetricsUpdated;
        public event Action<int> OnSelectionChanged;
        public event Action<Vector2> OnBlackHolePositionChanged;

        public ParticleData[] Particles => _particles;
        public int ParticleCount => _particleCount;
        public float ParticleRadius => _particleRadius;
        public float CellRadiusMultiplier => _cellRadiusMultiplier;
        public float CellSize => _particleRadius * _cellRadiusMultiplier;
        public CollisionMode ActiveCollisionMode => _collisionMode;
        public DistributionMode ActiveDistributionMode => _distributionMode;
        public Vector2 BoundsSize => _boundsSize;
        public Vector2 BoundsMin => -_boundsSize * 0.5f;
        public float BaseSpeed => _baseSpeed;
        public float PlanetRestitution => _planetRestitution;
        public bool BlackHoleEnabled => _blackHoleEnabled;
        public Vector2 BlackHolePosition => _blackHolePosition;
        public float BlackHoleGravity => _blackHoleGravity;
        public float OrbitalSpinStrength => _orbitalSpinStrength;
        public float OrbitalDamping => _orbitalDamping;
        public float BlackHoleCoreRadius => _blackHoleCoreRadius;
        public float BlackHolePullRadius => _blackHolePullRadius;
        public bool ConsumeAndRespawnPlanets => _consumeAndRespawnPlanets;
        public bool PlaceBlackHoleWithLeftClick => _placeBlackHoleWithLeftClick;
        public CollisionEngine Engine => _engine;
        public SimulationMetrics LatestMetrics => _latestMetrics;
        public int SelectedParticleIndex => _selectedParticleIndex;
        public bool IsPaused => _isPaused;
        public bool IsBenchmarkRunning => _isBenchmarkRunning;

        private void Reset()
        {
            _particleCount = 1500;
            _particleRadius = 0.22f;
            _cellRadiusMultiplier = 2f;
            _collisionMode = CollisionMode.UniformGridGpu;
            _distributionMode = DistributionMode.BlackHoleCollapse;
            _boundsSize = new Vector2(40f, 24f);
            _baseSpeed = 4.5f;
            _planetRestitution = 0.60f;
            _blackHoleEnabled = true;
            _blackHolePosition = Vector2.zero;
            _blackHoleGravity = 32f;
            _orbitalSpinStrength = 6.5f;
            _orbitalDamping = 0.35f;
            _blackHoleCoreRadius = 1.1f;
            _blackHolePullRadius = 28f;
            _consumeAndRespawnPlanets = false;
            _placeBlackHoleWithLeftClick = false;
        }

        private void OnValidate()
        {
            _particleCount = Mathf.Clamp(_particleCount, 10, 20000);
            _particleRadius = Mathf.Clamp(_particleRadius, 0.05f, 0.80f);
            _cellRadiusMultiplier = Mathf.Clamp(_cellRadiusMultiplier, 2f, 6f);
            _boundsSize.x = Mathf.Max(8f, _boundsSize.x);
            _boundsSize.y = Mathf.Max(6f, _boundsSize.y);
            _blackHoleCoreRadius = Mathf.Clamp(_blackHoleCoreRadius, 0.3f, 6f);
            _blackHolePullRadius = Mathf.Max(_blackHoleCoreRadius + 1f, _blackHolePullRadius);
            _blackHolePosition = ClampToBounds(_blackHolePosition);

            if (_mainCamera == null)
            {
                _mainCamera = Camera.main;
            }
        }

        private void Awake()
        {
            if (_mainCamera == null)
            {
                _mainCamera = Camera.main;
            }
            _engine.SetComputeShader(_collisionComputeShader);
        }

        private void OnEnable()
        {
            if (_pointAction != null && _pointAction.action != null)
            {
                _pointAction.action.Enable();
            }

            if (_clickAction != null && _clickAction.action != null)
            {
                _clickAction.action.Enable();
                _clickAction.action.performed += HandleLeftClickAction;
                _clickAction.action.canceled += HandleLeftClickCanceled;
            }

            _resolvedRightClickAction = ResolveRightClickAction();
            if (_resolvedRightClickAction != null)
            {
                _resolvedRightClickAction.Enable();
                _resolvedRightClickAction.performed += HandleRightClickAction;
                _resolvedRightClickAction.canceled += HandleRightClickCanceled;
            }
        }

        private void Start()
        {
            ResetSimulation();
        }

        private void OnDisable()
        {
            if (_clickAction != null && _clickAction.action != null)
            {
                _clickAction.action.performed -= HandleLeftClickAction;
                _clickAction.action.canceled -= HandleLeftClickCanceled;
                _clickAction.action.Disable();
            }

            if (_resolvedRightClickAction != null)
            {
                _resolvedRightClickAction.performed -= HandleRightClickAction;
                _resolvedRightClickAction.canceled -= HandleRightClickCanceled;
                if (_rightClickAction != null && _rightClickAction.action == _resolvedRightClickAction)
                {
                    _resolvedRightClickAction.Disable();
                }
                _resolvedRightClickAction = null;
            }

            if (_pointAction != null && _pointAction.action != null)
            {
                _pointAction.action.Disable();
            }

            _isDraggingBlackHoleLeft = false;
            _isDraggingBlackHoleRight = false;
        }

        private void OnDestroy()
        {
            _engine.Dispose();
        }

        private void Update()
        {
            UpdateInteractiveBlackHoleDrag();

            if (_isBenchmarkRunning || _isPaused)
            {
                return;
            }

            StepFrame(Time.deltaTime * _simulationSpeed);
        }

        public void StepFrame(float deltaTime)
        {
            _frameStopwatch.Restart();
            float dt = Mathf.Min(deltaTime, 0.033f);

            IntegratePositions(dt);

            SimulationMetrics metrics = _engine.StepCollisions(
                _particles,
                _particleCount,
                _particleRadius,
                BoundsMin,
                _boundsSize,
                CellSize,
                _collisionMode,
                true,
                _planetRestitution);

            _frameStopwatch.Stop();

            metrics.frameTimeMs = _frameStopwatch.Elapsed.TotalMilliseconds;
            float realDt = Time.unscaledDeltaTime > 0.00001f ? Time.unscaledDeltaTime : deltaTime;
            metrics.fps = realDt > 0.00001f ? 1f / realDt : 0f;
            PopulateBlackHoleMetrics(ref metrics);

            _latestMetrics = metrics;
            OnMetricsUpdated?.Invoke(metrics);
        }

        public SimulationMetrics StepCollisionOnlyForBenchmark(CollisionMode mode, float cellMultiplier)
        {
            SimulationMetrics metrics = _engine.StepCollisions(
                _particles,
                _particleCount,
                _particleRadius,
                BoundsMin,
                _boundsSize,
                _particleRadius * cellMultiplier,
                mode,
                false,
                _planetRestitution);

            PopulateBlackHoleMetrics(ref metrics);
            return metrics;
        }

        public void SetSimulationParameters(int count, CollisionMode mode, DistributionMode distribution, float cellRadiusMultiplier, bool resetParticles)
        {
            _particleCount = Mathf.Clamp(count, 10, 20000);
            _collisionMode = mode;
            _distributionMode = distribution;
            _cellRadiusMultiplier = Mathf.Clamp(cellRadiusMultiplier, 2f, 6f);
            _blackHoleEnabled = distribution == DistributionMode.BlackHoleCollapse;

            if (resetParticles)
            {
                ResetSimulation();
            }
        }

        public void SetCollisionMode(CollisionMode mode)
        {
            _collisionMode = mode;
        }

        public void SetDistributionMode(DistributionMode mode)
        {
            _distributionMode = mode;
            _blackHoleEnabled = mode == DistributionMode.BlackHoleCollapse;
            ResetSimulation();
        }

        public void SetParticleCount(int count)
        {
            _particleCount = Mathf.Clamp(count, 10, 20000);
            ResetSimulation();
        }

        public void SetParticleRadius(float radius)
        {
            _particleRadius = Mathf.Clamp(radius, 0.05f, 0.80f);
            int limit = Mathf.Min(_particleCount, _particles.Length);
            for (int i = 0; i < limit; i++)
            {
                _particles[i].radius = _particleRadius;
            }
        }

        public void SetCellRadiusMultiplier(float multiplier)
        {
            _cellRadiusMultiplier = Mathf.Clamp(multiplier, 2f, 6f);
        }

        public void SetBaseSpeed(float speed)
        {
            _baseSpeed = Mathf.Clamp(speed, 0f, 20f);
        }

        public void SetPlanetRestitution(float restitution)
        {
            _planetRestitution = Mathf.Clamp(restitution, 0.05f, 1f);
        }

        public float SimulationSpeed => _simulationSpeed;

        public void SetSimulationSpeed(float speed)
        {
            _simulationSpeed = Mathf.Clamp(speed, 0.1f, 3f);
        }

        public void SetBlackHoleEnabled(bool enabled)
        {
            _blackHoleEnabled = enabled;
        }

        public void SetBlackHolePosition(Vector2 worldPos)
        {
            Vector2 clamped = ClampToBounds(worldPos);
            if ((_blackHolePosition - clamped).sqrMagnitude > 0.000001f)
            {
                _blackHolePosition = clamped;
                OnBlackHolePositionChanged?.Invoke(_blackHolePosition);
            }
        }

        [ContextMenu("Centralizar Buraco Negro")]
        public void CenterBlackHole()
        {
            SetBlackHolePosition(Vector2.zero);
        }

        public void SetBlackHoleGravity(float gravity)
        {
            _blackHoleGravity = Mathf.Clamp(gravity, 0f, 150f);
        }

        public void SetOrbitalSpinStrength(float spin)
        {
            _orbitalSpinStrength = Mathf.Clamp(spin, 0f, 25f);
        }

        public void SetOrbitalDamping(float damping)
        {
            _orbitalDamping = Mathf.Clamp(damping, 0f, 3f);
        }

        public void SetBlackHoleCoreRadius(float coreRadius)
        {
            _blackHoleCoreRadius = Mathf.Clamp(coreRadius, 0.3f, 6f);
            if (_blackHolePullRadius < _blackHoleCoreRadius + 1f)
            {
                _blackHolePullRadius = _blackHoleCoreRadius + 1f;
            }
        }

        public void SetBlackHolePullRadius(float pullRadius)
        {
            _blackHolePullRadius = Mathf.Clamp(Mathf.Max(_blackHoleCoreRadius + 1f, pullRadius), 2f, 55f);
        }

        public void SetConsumeAndRespawnPlanets(bool consume)
        {
            _consumeAndRespawnPlanets = consume;
        }

        public void SetPlaceBlackHoleWithLeftClick(bool enabled)
        {
            _placeBlackHoleWithLeftClick = enabled;
        }

        public void SetPointerOverUi(bool isOverUi)
        {
            _isPointerOverUi = isOverUi;
        }

        public void SetPaused(bool paused)
        {
            _isPaused = paused;
        }

        public void SetBenchmarkRunning(bool running)
        {
            _isBenchmarkRunning = running;
        }

        [ContextMenu("Resetar Simulação")]
        public void ResetSimulation()
        {
            if (_particles.Length < _particleCount)
            {
                _particles = new ParticleData[Mathf.NextPowerOfTwo(Mathf.Max(256, _particleCount))];
            }

            _planetsSwallowedCount = 0;
            _selectedParticleIndex = -1;
            OnSelectionChanged?.Invoke(_selectedParticleIndex);

            Vector2 min = BoundsMin;
            Vector2 max = BoundsMin + _boundsSize;
            float margin = _particleRadius * 2f;
            _blackHolePosition = ClampToBounds(_blackHolePosition);

            System.Random rng = new System.Random(42);

            if (_distributionMode == DistributionMode.BlackHoleCollapse)
            {
                float minOrbit = _blackHoleCoreRadius + _particleRadius * 2.5f;
                float maxOrbit = Mathf.Min(_boundsSize.x, _boundsSize.y) * 0.46f;
                if (maxOrbit <= minOrbit)
                {
                    maxOrbit = minOrbit + 2f;
                }

                for (int i = 0; i < _particleCount; i++)
                {
                    double angle = rng.NextDouble() * Math.PI * 2.0;
                    float radialT = Mathf.Sqrt((float)rng.NextDouble());
                    float dist = Mathf.Lerp(minOrbit, maxOrbit, radialT);

                    Vector2 dir = new Vector2(Mathf.Cos((float)angle), Mathf.Sin((float)angle));
                    Vector2 pos = _blackHolePosition + dir * dist;
                    pos.x = Mathf.Clamp(pos.x, min.x + margin, max.x - margin);
                    pos.y = Mathf.Clamp(pos.y, min.y + margin, max.y - margin);

                    Vector2 radialToHole = (_blackHolePosition - pos);
                    Vector2 radialNorm = radialToHole.sqrMagnitude > 0.0001f ? radialToHole.normalized : -dir;
                    Vector2 tangent = new Vector2(-radialNorm.y, radialNorm.x);

                    float orbitSpeed = _orbitalSpinStrength > 0.01f ? _orbitalSpinStrength : _baseSpeed;
                    Vector2 initialVel = tangent * orbitSpeed + radialNorm * (_baseSpeed * 0.2f);

                    _particles[i] = new ParticleData
                    {
                        id = i,
                        position = pos,
                        velocity = initialVel,
                        radius = _particleRadius,
                        mass = 1f,
                        planetPaletteIndex = rng.Next(0, 1024),
                        visualScale = Mathf.Lerp(0.75f, 1.35f, (float)rng.NextDouble())
                    };
                }
            }
            else if (_distributionMode == DistributionMode.Clustered)
            {
                Vector2[] centers =
                {
                    new Vector2(-_boundsSize.x * 0.25f, _boundsSize.y * 0.2f),
                    new Vector2(_boundsSize.x * 0.25f, -_boundsSize.y * 0.2f),
                    Vector2.zero
                };

                for (int i = 0; i < _particleCount; i++)
                {
                    Vector2 center = centers[i % centers.Length];
                    double angle = rng.NextDouble() * Math.PI * 2.0;
                    float dist = (float)rng.NextDouble() * (_boundsSize.y * 0.22f);
                    Vector2 pos = center + new Vector2(Mathf.Cos((float)angle) * dist, Mathf.Sin((float)angle) * dist);
                    pos.x = Mathf.Clamp(pos.x, min.x + margin, max.x - margin);
                    pos.y = Mathf.Clamp(pos.y, min.y + margin, max.y - margin);

                    double vAngle = rng.NextDouble() * Math.PI * 2.0;
                    _particles[i] = new ParticleData
                    {
                        id = i,
                        position = pos,
                        velocity = new Vector2(Mathf.Cos((float)vAngle), Mathf.Sin((float)vAngle)) * _baseSpeed,
                        radius = _particleRadius,
                        mass = 1f,
                        planetPaletteIndex = rng.Next(0, 1024),
                        visualScale = Mathf.Lerp(0.75f, 1.35f, (float)rng.NextDouble())
                    };
                }
            }
            else if (_distributionMode == DistributionMode.Sparse)
            {
                for (int i = 0; i < _particleCount; i++)
                {
                    float x = Mathf.Lerp(min.x + margin, max.x - margin, (float)rng.NextDouble());
                    float y = Mathf.Lerp(min.y + margin, max.y - margin, (float)rng.NextDouble());

                    double vAngle = rng.NextDouble() * Math.PI * 2.0;
                    _particles[i] = new ParticleData
                    {
                        id = i,
                        position = new Vector2(x, y),
                        velocity = new Vector2(Mathf.Cos((float)vAngle), Mathf.Sin((float)vAngle)) * (_baseSpeed * 0.35f),
                        radius = _particleRadius,
                        mass = 1f,
                        planetPaletteIndex = rng.Next(0, 1024),
                        visualScale = Mathf.Lerp(0.75f, 1.35f, (float)rng.NextDouble())
                    };
                }
            }
            else
            {
                for (int i = 0; i < _particleCount; i++)
                {
                    float x = Mathf.Lerp(min.x + margin, max.x - margin, (float)rng.NextDouble());
                    float y = Mathf.Lerp(min.y + margin, max.y - margin, (float)rng.NextDouble());

                    double vAngle = rng.NextDouble() * Math.PI * 2.0;
                    _particles[i] = new ParticleData
                    {
                        id = i,
                        position = new Vector2(x, y),
                        velocity = new Vector2(Mathf.Cos((float)vAngle), Mathf.Sin((float)vAngle)) * _baseSpeed,
                        radius = _particleRadius,
                        mass = 1f,
                        planetPaletteIndex = i & 3
                    };
                }
            }
        }

        private void IntegratePositions(float dt)
        {
            Vector2 min = BoundsMin;
            Vector2 max = BoundsMin + _boundsSize;
            float r = _particleRadius;

            float pullRadiusSq = _blackHolePullRadius * _blackHolePullRadius;
            float minCoreDist = _blackHoleCoreRadius + r;
            float minCoreDistSq = minCoreDist * minCoreDist;
            float coreZoneDist = _blackHoleCoreRadius * 2.5f + r * 2f;
            float coreZoneDistSq = coreZoneDist * coreZoneDist;
            float maxPlanetSpeed = Mathf.Max(8f, _baseSpeed * 2.4f + _blackHoleGravity * 0.38f + _orbitalSpinStrength);
            float maxPlanetSpeedSq = maxPlanetSpeed * maxPlanetSpeed;

            int pulledCount = 0;
            int coreCount = 0;
            double distanceSum = 0.0;

            for (int i = 0; i < _particleCount; i++)
            {
                Vector2 pos = _particles[i].position;
                Vector2 vel = _particles[i].velocity;

                if (_blackHoleEnabled)
                {
                    Vector2 toHole = _blackHolePosition - pos;
                    float distSq = toHole.sqrMagnitude;

                    if (distSq <= pullRadiusSq)
                    {
                        pulledCount++;
                        float dist = Mathf.Sqrt(distSq);
                        distanceSum += dist;

                        Vector2 radialDir = dist > 0.0001f ? (toHole / dist) : Vector2.up;
                        Vector2 tangentDir = new Vector2(-radialDir.y, radialDir.x);

                        float proximityBoost = 1f + (_blackHolePullRadius / Mathf.Max(_blackHoleCoreRadius, dist)) * 0.25f;
                        vel += radialDir * (_blackHoleGravity * proximityBoost * dt);

                        if (_orbitalSpinStrength > 0.001f)
                        {
                            float currentTangential = Vector2.Dot(vel, tangentDir);
                            float targetTangential = _orbitalSpinStrength;
                            vel += tangentDir * ((targetTangential - currentTangential) * Mathf.Min(1f, 2.2f * dt));
                        }

                        if (_orbitalDamping > 0.0001f)
                        {
                            vel *= Mathf.Max(0f, 1f - _orbitalDamping * dt);
                        }
                    }
                    else
                    {
                        distanceSum += Mathf.Sqrt(distSq);
                    }

                    if (vel.sqrMagnitude > maxPlanetSpeedSq)
                    {
                        vel = vel.normalized * maxPlanetSpeed;
                    }
                }

                pos += vel * dt;

                if (_blackHoleEnabled)
                {
                    Vector2 fromHole = pos - _blackHolePosition;
                    float afterDistSq = fromHole.sqrMagnitude;

                    if (afterDistSq <= coreZoneDistSq)
                    {
                        coreCount++;
                    }

                    if (afterDistSq < minCoreDistSq)
                    {
                        if (_consumeAndRespawnPlanets)
                        {
                            _planetsSwallowedCount++;
                            RespawnPlanetInOuterOrbit(ref pos, ref vel, min, max, r * 2f);
                        }
                        else
                        {
                            float afterDist = Mathf.Sqrt(afterDistSq);
                            Vector2 outNormal;
                            if (afterDist > 0.0001f)
                            {
                                outNormal = fromHole / afterDist;
                            }
                            else
                            {
                                float fallbackAngle = (i & 255) * 0.02454369f;
                                outNormal = new Vector2(Mathf.Cos(fallbackAngle), Mathf.Sin(fallbackAngle));
                            }

                            pos = _blackHolePosition + outNormal * minCoreDist;
                            float radialOutVel = Vector2.Dot(vel, outNormal);
                            if (radialOutVel < 0f)
                            {
                                vel -= outNormal * (radialOutVel * (1f + _planetRestitution * 0.3f));
                            }
                        }
                    }
                }

                if (pos.x - r < min.x)
                {
                    pos.x = min.x + r;
                    vel.x = Mathf.Abs(vel.x);
                }
                else if (pos.x + r > max.x)
                {
                    pos.x = max.x - r;
                    vel.x = -Mathf.Abs(vel.x);
                }

                if (pos.y - r < min.y)
                {
                    pos.y = min.y + r;
                    vel.y = Mathf.Abs(vel.y);
                }
                else if (pos.y + r > max.y)
                {
                    pos.y = max.y - r;
                    vel.y = -Mathf.Abs(vel.y);
                }

                _particles[i].position = pos;
                _particles[i].velocity = vel;
            }

            _planetsInPullRadius = pulledCount;
            _planetsInCoreZone = coreCount;
            _averageDistanceToBlackHole = _particleCount > 0 ? (float)(distanceSum / _particleCount) : 0f;
        }

        private void RespawnPlanetInOuterOrbit(ref Vector2 pos, ref Vector2 vel, Vector2 min, Vector2 max, float margin)
        {
            _respawnSeed = _respawnSeed * 1664525u + 1013904223u;
            float rand01A = (_respawnSeed & 0x00FFFFFFu) / 16777216f;
            _respawnSeed = _respawnSeed * 1664525u + 1013904223u;
            float rand01B = (_respawnSeed & 0x00FFFFFFu) / 16777216f;

            float angle = rand01A * Mathf.PI * 2f;
            float maxOrbit = Mathf.Min(_boundsSize.x, _boundsSize.y) * 0.45f;
            float minOrbit = Mathf.Max(_blackHoleCoreRadius + margin * 2f, maxOrbit * 0.65f);
            float dist = Mathf.Lerp(minOrbit, Mathf.Max(minOrbit + 1f, maxOrbit), rand01B);

            Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            pos = _blackHolePosition + dir * dist;
            pos.x = Mathf.Clamp(pos.x, min.x + margin, max.x - margin);
            pos.y = Mathf.Clamp(pos.y, min.y + margin, max.y - margin);

            Vector2 toHole = (_blackHolePosition - pos).normalized;
            Vector2 tangent = new Vector2(-toHole.y, toHole.x);
            float orbitSpeed = _orbitalSpinStrength > 0.1f ? _orbitalSpinStrength : Mathf.Max(2f, _baseSpeed);
            vel = tangent * orbitSpeed;
        }

        private void PopulateBlackHoleMetrics(ref SimulationMetrics metrics)
        {
            metrics.blackHoleEnabled = _blackHoleEnabled;
            metrics.blackHolePosition = _blackHolePosition;
            metrics.planetsInPullRadius = _planetsInPullRadius;
            metrics.planetsInCoreZone = _planetsInCoreZone;
            metrics.planetsSwallowedCount = _planetsSwallowedCount;
            metrics.averageDistanceToBlackHole = _averageDistanceToBlackHole;

            long totalBrutePairs = (long)_particleCount * (_particleCount - 1) / 2;
            float pairRatio = totalBrutePairs > 0 ? (float)((double)metrics.candidatePairsCount / totalBrutePairs) : 0f;
            float pairPressure = Mathf.Clamp01(pairRatio / 0.06f);
            float cellPressure = Mathf.Clamp01(metrics.maxParticlesInCell / 250f);
            float load = Mathf.Clamp01(Mathf.Max(pairPressure, cellPressure)) * 100f;
            metrics.clusteringLoadPercent = load;

            if (load >= 85f || metrics.maxParticlesInCell >= 220 || pairRatio >= 0.055f)
            {
                metrics.gridRegime = GridRegimeState.Collapsed;
            }
            else if (load >= 60f || metrics.maxParticlesInCell >= 140 || pairRatio >= 0.035f)
            {
                metrics.gridRegime = GridRegimeState.Critical;
            }
            else if (load >= 35f || metrics.maxParticlesInCell >= 75 || pairRatio >= 0.015f)
            {
                metrics.gridRegime = GridRegimeState.HighDensity;
            }
            else if (load >= 15f || metrics.maxParticlesInCell >= 25 || pairRatio >= 0.005f)
            {
                metrics.gridRegime = GridRegimeState.Moderate;
            }
            else
            {
                metrics.gridRegime = GridRegimeState.Dispersed;
            }
        }

        private InputAction ResolveRightClickAction()
        {
            if (_rightClickAction != null && _rightClickAction.action != null)
            {
                return _rightClickAction.action;
            }

            if (_clickAction != null && _clickAction.action != null && _clickAction.action.actionMap != null)
            {
                return _clickAction.action.actionMap.FindAction("RightClick", false);
            }

            if (_pointAction != null && _pointAction.action != null && _pointAction.action.actionMap != null)
            {
                return _pointAction.action.actionMap.FindAction("RightClick", false);
            }

            return null;
        }

        private void HandleRightClickAction(InputAction.CallbackContext context)
        {
            if (_isPointerOverUi || !context.ReadValueAsButton())
            {
                return;
            }

            if (TryGetPointerWorldPosition(out Vector2 worldPos))
            {
                _isDraggingBlackHoleRight = true;
                if (!_blackHoleEnabled)
                {
                    _blackHoleEnabled = true;
                }
                SetBlackHolePosition(worldPos);
            }
        }

        private void HandleRightClickCanceled(InputAction.CallbackContext context)
        {
            _isDraggingBlackHoleRight = false;
        }

        private void HandleLeftClickAction(InputAction.CallbackContext context)
        {
            if (!context.ReadValueAsButton())
            {
                _isDraggingBlackHoleLeft = false;
                return;
            }

            if (_isPointerOverUi || !TryGetPointerWorldPosition(out Vector2 worldPos))
            {
                return;
            }

            float grabHoleRadius = Mathf.Max(_blackHoleCoreRadius * 1.45f, _particleRadius * 3.5f);
            bool clickedOnBlackHole = _blackHoleEnabled && (worldPos - _blackHolePosition).sqrMagnitude <= grabHoleRadius * grabHoleRadius;

            if (_placeBlackHoleWithLeftClick || clickedOnBlackHole)
            {
                _isDraggingBlackHoleLeft = true;
                if (!_blackHoleEnabled)
                {
                    _blackHoleEnabled = true;
                }
                SetBlackHolePosition(worldPos);
                return;
            }

            float bestDistSq = (_particleRadius * 2.6f) * (_particleRadius * 2.6f);
            int bestIndex = -1;

            for (int i = 0; i < _particleCount; i++)
            {
                float dSq = (_particles[i].position - worldPos).sqrMagnitude;
                if (dSq <= bestDistSq)
                {
                    bestDistSq = dSq;
                    bestIndex = i;
                }
            }

            _selectedParticleIndex = bestIndex;
            OnSelectionChanged?.Invoke(_selectedParticleIndex);
        }

        private void HandleLeftClickCanceled(InputAction.CallbackContext context)
        {
            _isDraggingBlackHoleLeft = false;
        }

        private void UpdateInteractiveBlackHoleDrag()
        {
            if (!_isDraggingBlackHoleLeft && !_isDraggingBlackHoleRight)
            {
                return;
            }

            if (_isDraggingBlackHoleLeft && (_clickAction == null || _clickAction.action == null || !_clickAction.action.IsPressed()))
            {
                _isDraggingBlackHoleLeft = false;
            }

            if (_isDraggingBlackHoleRight && (_resolvedRightClickAction == null || !_resolvedRightClickAction.IsPressed()))
            {
                _isDraggingBlackHoleRight = false;
            }

            if ((_isDraggingBlackHoleLeft || _isDraggingBlackHoleRight) && !_isPointerOverUi && TryGetPointerWorldPosition(out Vector2 worldPos))
            {
                SetBlackHolePosition(worldPos);
            }
        }

        private bool TryGetPointerWorldPosition(out Vector2 worldPos)
        {
            worldPos = Vector2.zero;
            if (_mainCamera == null || _pointAction == null || _pointAction.action == null)
            {
                return false;
            }

            Vector2 screenPos = _pointAction.action.ReadValue<Vector2>();
            if (screenPos.x < 0f || screenPos.y < 0f || screenPos.x > Screen.width || screenPos.y > Screen.height)
            {
                return false;
            }

            Vector3 worldPos3 = _mainCamera.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, -_mainCamera.transform.position.z));
            worldPos = new Vector2(worldPos3.x, worldPos3.y);
            return true;
        }

        private Vector2 ClampToBounds(Vector2 position)
        {
            Vector2 half = _boundsSize * 0.5f;
            float margin = Mathf.Max(0.5f, _blackHoleCoreRadius * 0.5f);
            float maxX = Mathf.Max(0f, half.x - margin);
            float maxY = Mathf.Max(0f, half.y - margin);
            return new Vector2(
                Mathf.Clamp(position.x, -maxX, maxX),
                Mathf.Clamp(position.y, -maxY, maxY));
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.6f, 0.7f, 0.9f, 0.8f);
            Gizmos.DrawWireCube(Vector3.zero, new Vector3(_boundsSize.x, _boundsSize.y, 0.1f));

            if (_blackHoleEnabled)
            {
                Vector3 holeCenter = new Vector3(_blackHolePosition.x, _blackHolePosition.y, 0f);
                Gizmos.color = new Color(0.95f, 0.45f, 0.15f, 0.9f);
                Gizmos.DrawWireSphere(holeCenter, _blackHoleCoreRadius);

                Gizmos.color = new Color(0.45f, 0.65f, 1f, 0.35f);
                Gizmos.DrawWireSphere(holeCenter, _blackHolePullRadius);
            }
        }
    }
}
