using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;

namespace ParticleSim.UI
{
    [RequireComponent(typeof(UIDocument))]
    [DisallowMultipleComponent]
    [AddComponentMenu("ParticleSim/Simulator HUD View")]
    public sealed class SimulatorHUDView : MonoBehaviour
    {
        [Header("Referências")]
        [Tooltip("Documento UI Toolkit principal da HUD.")]
        [SerializeField] private UIDocument _uiDocument;

        [Tooltip("Simulador 2D de planetas e buraco negro.")]
        [SerializeField] private ParticleSimulator2D _simulator;

        [Tooltip("Renderizador 2D instanciado e de debug visual.")]
        [SerializeField] private ParticleRenderer2D _renderer;

        [Tooltip("Executor automático da bateria de benchmarks.")]
        [SerializeField] private BenchmarkRunner _benchmarkRunner;

        private static readonly List<string> ModeChoices = new List<string>
        {
            "Força Bruta (CPU)",
            "Uniform Grid (CPU)",
            "Uniform Grid + GPU"
        };

        private static readonly List<string> DistributionChoices = new List<string>
        {
            "Uniforme",
            "Sistemas Agrupados",
            "Órbita / Buraco Negro",
            "Esparsa"
        };

        private VisualElement _leftPanel;
        private VisualElement _rightPanel;
        private VisualElement _topCollapsePanel;
        private VisualElement _collapseBarFill;
        private VisualElement _benchmarkModal;

        private Label _valCollapseLoad;
        private Label _lblSelection;
        private Label _lblBenchmarkSummary;
        private Label _lblBenchmarkStatus;

        private Label _valFps;
        private Label _valParticles;
        private Label _valCandidates;
        private Label _valCollisions;
        private Label _valReduction;
        private Label _valGridBuild;
        private Label _valNeighborBuild;
        private Label _valCpuGpu;
        private Label _valShader;
        private Label _valGpuCpu;
        private Label _valTotalCollision;
        private Label _valFrameTime;
        private Label _valCells;
        private Label _valMaxCell;
        private Label _valBhPos;
        private Label _valBhCaptured;
        private Label _valBhSwallowed;
        private Label _valBhState;

        private DropdownField _dropdownMode;
        private DropdownField _dropdownDistribution;
        private SliderInt _sliderCount;
        private Slider _sliderCellMult;
        private Slider _sliderPlanetRadius;
        private Slider _sliderPlanetSpeed;
        private Slider _sliderRestitution;
        private Slider _sliderSimSpeed;
        private Slider _sliderBhGravity;
        private Slider _sliderBhSpin;
        private Slider _sliderBhDamping;
        private Slider _sliderBhCoreRadius;
        private Slider _sliderBhPullRadius;
        private Slider _sliderBhPosX;
        private Slider _sliderBhPosY;

        private Toggle _toggleBhActive;
        private Toggle _toggleBhPlaceMode;
        private Toggle _toggleBhConsume;
        private Toggle _toggleGrid;
        private Toggle _toggleOccupied;
        private Toggle _toggleCollisions;
        private Toggle _toggleNeighbors;
        private Toggle _toggleBhGizmos;

        private Button _btnBhCenter;
        private Button _btnPause;
        private Button _btnReset;
        private Button _btnBenchmark;
        private Button _btnOpenBenchmarkFolder;
        private Button _btnCloseModal;
        private ProgressBar _benchmarkProgress;

        private Button _btnCount100;
        private Button _btnCount500;
        private Button _btnCount1000;
        private Button _btnCount5000;
        private Button _btnCount10000;
        private Button _btnCount20000;

        private Button _btnCell2r;
        private Button _btnCell3r;
        private Button _btnCell4r;

        private int _hoveredPanelCount;
        private string _lastBenchmarkFolderPath;

        private void Reset()
        {
            TryGetComponent(out _uiDocument);
        }

        private void OnValidate()
        {
            if (_uiDocument == null)
            {
                TryGetComponent(out _uiDocument);
            }
        }

        private void Awake()
        {
            if (_uiDocument == null)
            {
                TryGetComponent(out _uiDocument);
            }
        }

        private void OnEnable()
        {
            if (_uiDocument == null || _uiDocument.rootVisualElement == null)
            {
                return;
            }

            _hoveredPanelCount = 0;
            VisualElement root = _uiDocument.rootVisualElement;
            QueryElements(root);
            SyncInitialControlValues();
            RegisterCallbacks();
        }

        private void OnDisable()
        {
            UnregisterCallbacks();
            _hoveredPanelCount = 0;
            _simulator?.SetPointerOverUi(false);
        }

        private void QueryElements(VisualElement root)
        {
            _leftPanel = root.Q<VisualElement>("LeftPanel");
            _rightPanel = root.Q<VisualElement>("RightPanel");
            _topCollapsePanel = root.Q<VisualElement>("TopCollapsePanel");
            _collapseBarFill = root.Q<VisualElement>("CollapseBarFill");
            _benchmarkModal = root.Q<VisualElement>("BenchmarkModal");

            _valCollapseLoad = root.Q<Label>("ValCollapseLoad");
            _lblSelection = root.Q<Label>("LblSelection");
            _lblBenchmarkSummary = root.Q<Label>("LblBenchmarkSummary");
            _lblBenchmarkStatus = root.Q<Label>("LblBenchmarkStatus");

            _valFps = root.Q<Label>("ValFps");
            _valParticles = root.Q<Label>("ValParticles");
            _valCandidates = root.Q<Label>("ValCandidates");
            _valCollisions = root.Q<Label>("ValCollisions");
            _valReduction = root.Q<Label>("ValReduction");
            _valGridBuild = root.Q<Label>("ValGridBuild");
            _valNeighborBuild = root.Q<Label>("ValNeighborBuild");
            _valCpuGpu = root.Q<Label>("ValCpuGpu");
            _valShader = root.Q<Label>("ValShader");
            _valGpuCpu = root.Q<Label>("ValGpuCpu");
            _valTotalCollision = root.Q<Label>("ValTotalCollision");
            _valFrameTime = root.Q<Label>("ValFrameTime");
            _valCells = root.Q<Label>("ValCells");
            _valMaxCell = root.Q<Label>("ValMaxCell");
            _valBhPos = root.Q<Label>("ValBhPos");
            _valBhCaptured = root.Q<Label>("ValBhCaptured");
            _valBhSwallowed = root.Q<Label>("ValBhSwallowed");
            _valBhState = root.Q<Label>("ValBhState");

            _dropdownMode = root.Q<DropdownField>("DropdownMode");
            _dropdownDistribution = root.Q<DropdownField>("DropdownDistribution");
            _sliderCount = root.Q<SliderInt>("SliderCount");
            _sliderCellMult = root.Q<Slider>("SliderCellMult");
            _sliderPlanetRadius = root.Q<Slider>("SliderPlanetRadius");
            _sliderPlanetSpeed = root.Q<Slider>("SliderPlanetSpeed");
            _sliderRestitution = root.Q<Slider>("SliderRestitution");
            _sliderSimSpeed = root.Q<Slider>("SliderSimSpeed");
            _sliderBhGravity = root.Q<Slider>("SliderBhGravity");
            _sliderBhSpin = root.Q<Slider>("SliderBhSpin");
            _sliderBhDamping = root.Q<Slider>("SliderBhDamping");
            _sliderBhCoreRadius = root.Q<Slider>("SliderBhCoreRadius");
            _sliderBhPullRadius = root.Q<Slider>("SliderBhPullRadius");
            _sliderBhPosX = root.Q<Slider>("SliderBhPosX");
            _sliderBhPosY = root.Q<Slider>("SliderBhPosY");

            _toggleBhActive = root.Q<Toggle>("ToggleBhActive");
            _toggleBhPlaceMode = root.Q<Toggle>("ToggleBhPlaceMode");
            _toggleBhConsume = root.Q<Toggle>("ToggleBhConsume");
            _toggleGrid = root.Q<Toggle>("ToggleGrid");
            _toggleOccupied = root.Q<Toggle>("ToggleOccupied");
            _toggleCollisions = root.Q<Toggle>("ToggleCollisions");
            _toggleNeighbors = root.Q<Toggle>("ToggleNeighbors");
            _toggleBhGizmos = root.Q<Toggle>("ToggleBhGizmos");

            _btnBhCenter = root.Q<Button>("BtnBhCenter");
            _btnPause = root.Q<Button>("BtnPause");
            _btnReset = root.Q<Button>("BtnReset");
            _btnBenchmark = root.Q<Button>("BtnBenchmark");
            _btnOpenBenchmarkFolder = root.Q<Button>("BtnOpenBenchmarkFolder");
            _btnCloseModal = root.Q<Button>("BtnCloseModal");
            _benchmarkProgress = root.Q<ProgressBar>("BenchmarkProgress");

            _btnCount100 = root.Q<Button>("BtnCount100");
            _btnCount500 = root.Q<Button>("BtnCount500");
            _btnCount1000 = root.Q<Button>("BtnCount1000");
            _btnCount5000 = root.Q<Button>("BtnCount5000");
            _btnCount10000 = root.Q<Button>("BtnCount10000");
            _btnCount20000 = root.Q<Button>("BtnCount20000");

            _btnCell2r = root.Q<Button>("BtnCell2r");
            _btnCell3r = root.Q<Button>("BtnCell3r");
            _btnCell4r = root.Q<Button>("BtnCell4r");
        }

        private void SyncInitialControlValues()
        {
            if (_dropdownMode != null)
            {
                int modeIdx = _simulator != null ? Mathf.Clamp((int)_simulator.ActiveCollisionMode, 0, 2) : 2;
                _dropdownMode.choices = ModeChoices;
                _dropdownMode.SetValueWithoutNotify(ModeChoices[modeIdx]);
            }

            if (_dropdownDistribution != null)
            {
                int distIdx = _simulator != null ? Mathf.Clamp((int)_simulator.ActiveDistributionMode, 0, 3) : 2;
                _dropdownDistribution.choices = DistributionChoices;
                _dropdownDistribution.SetValueWithoutNotify(DistributionChoices[distIdx]);
            }

            if (_lblSelection != null)
            {
                _lblSelection.text = string.Empty;
                _lblSelection.style.display = DisplayStyle.None;
            }

            if (_simulator != null)
            {
                Vector2 halfBounds = _simulator.BoundsSize * 0.5f;
                if (_sliderBhPosX != null)
                {
                    _sliderBhPosX.lowValue = -halfBounds.x + 0.5f;
                    _sliderBhPosX.highValue = halfBounds.x - 0.5f;
                    _sliderBhPosX.SetValueWithoutNotify(_simulator.BlackHolePosition.x);
                }

                if (_sliderBhPosY != null)
                {
                    _sliderBhPosY.lowValue = -halfBounds.y + 0.5f;
                    _sliderBhPosY.highValue = halfBounds.y - 0.5f;
                    _sliderBhPosY.SetValueWithoutNotify(_simulator.BlackHolePosition.y);
                }

                _sliderCount?.SetValueWithoutNotify(_simulator.ParticleCount);
                _sliderCellMult?.SetValueWithoutNotify(_simulator.CellRadiusMultiplier);
                _sliderPlanetRadius?.SetValueWithoutNotify(_simulator.ParticleRadius);
                _sliderPlanetSpeed?.SetValueWithoutNotify(_simulator.BaseSpeed);
                _sliderRestitution?.SetValueWithoutNotify(_simulator.PlanetRestitution);
                _sliderSimSpeed?.SetValueWithoutNotify(_simulator.SimulationSpeed);

                _toggleBhActive?.SetValueWithoutNotify(_simulator.BlackHoleEnabled);
                _toggleBhPlaceMode?.SetValueWithoutNotify(_simulator.PlaceBlackHoleWithLeftClick);
                _toggleBhConsume?.SetValueWithoutNotify(_simulator.ConsumeAndRespawnPlanets);
                _sliderBhGravity?.SetValueWithoutNotify(_simulator.BlackHoleGravity);
                _sliderBhSpin?.SetValueWithoutNotify(_simulator.OrbitalSpinStrength);
                _sliderBhDamping?.SetValueWithoutNotify(_simulator.OrbitalDamping);
                _sliderBhCoreRadius?.SetValueWithoutNotify(_simulator.BlackHoleCoreRadius);
                _sliderBhPullRadius?.SetValueWithoutNotify(_simulator.BlackHolePullRadius);
            }

            if (_renderer != null)
            {
                _toggleGrid?.SetValueWithoutNotify(_renderer.ShowGrid);
                _toggleOccupied?.SetValueWithoutNotify(_renderer.ShowOccupiedCells);
                _toggleCollisions?.SetValueWithoutNotify(_renderer.HighlightCollisions);
                _toggleNeighbors?.SetValueWithoutNotify(_renderer.ShowSelectedNeighbors);
                _toggleBhGizmos?.SetValueWithoutNotify(_renderer.ShowBlackHoleGizmos);
            }

            UpdatePauseButtonText();
        }

        private void RegisterCallbacks()
        {
            if (_simulator != null)
            {
                _simulator.OnMetricsUpdated += HandleMetricsUpdated;
                _simulator.OnSelectionChanged += HandleSelectionChanged;
                _simulator.OnBlackHolePositionChanged += HandleBlackHolePositionChanged;
            }

            if (_benchmarkRunner != null)
            {
                _benchmarkRunner.OnBenchmarkProgress += HandleBenchmarkProgress;
                _benchmarkRunner.OnBenchmarkCompleted += HandleBenchmarkCompleted;
            }

            _leftPanel?.RegisterCallback<PointerEnterEvent>(HandlePanelPointerEnter);
            _leftPanel?.RegisterCallback<PointerLeaveEvent>(HandlePanelPointerLeave);
            _rightPanel?.RegisterCallback<PointerEnterEvent>(HandlePanelPointerEnter);
            _rightPanel?.RegisterCallback<PointerLeaveEvent>(HandlePanelPointerLeave);
            _benchmarkModal?.RegisterCallback<PointerEnterEvent>(HandlePanelPointerEnter);
            _benchmarkModal?.RegisterCallback<PointerLeaveEvent>(HandlePanelPointerLeave);

            _dropdownMode?.RegisterValueChangedCallback(HandleModeChanged);
            _dropdownDistribution?.RegisterValueChangedCallback(HandleDistributionChanged);
            _sliderCount?.RegisterValueChangedCallback(HandleSliderCountChanged);
            _sliderCellMult?.RegisterValueChangedCallback(HandleSliderCellMultChanged);
            _sliderPlanetRadius?.RegisterValueChangedCallback(HandleSliderPlanetRadiusChanged);
            _sliderPlanetSpeed?.RegisterValueChangedCallback(HandleSliderPlanetSpeedChanged);
            _sliderRestitution?.RegisterValueChangedCallback(HandleSliderRestitutionChanged);
            _sliderSimSpeed?.RegisterValueChangedCallback(HandleSliderSimSpeedChanged);

            _toggleBhActive?.RegisterValueChangedCallback(HandleToggleBhActive);
            _toggleBhPlaceMode?.RegisterValueChangedCallback(HandleToggleBhPlaceMode);
            _toggleBhConsume?.RegisterValueChangedCallback(HandleToggleBhConsume);
            _sliderBhGravity?.RegisterValueChangedCallback(HandleSliderBhGravityChanged);
            _sliderBhSpin?.RegisterValueChangedCallback(HandleSliderBhSpinChanged);
            _sliderBhDamping?.RegisterValueChangedCallback(HandleSliderBhDampingChanged);
            _sliderBhCoreRadius?.RegisterValueChangedCallback(HandleSliderBhCoreRadiusChanged);
            _sliderBhPullRadius?.RegisterValueChangedCallback(HandleSliderBhPullRadiusChanged);
            _sliderBhPosX?.RegisterValueChangedCallback(HandleSliderBhPosXChanged);
            _sliderBhPosY?.RegisterValueChangedCallback(HandleSliderBhPosYChanged);

            _toggleGrid?.RegisterValueChangedCallback(HandleToggleGrid);
            _toggleOccupied?.RegisterValueChangedCallback(HandleToggleOccupied);
            _toggleCollisions?.RegisterValueChangedCallback(HandleToggleCollisions);
            _toggleNeighbors?.RegisterValueChangedCallback(HandleToggleNeighbors);
            _toggleBhGizmos?.RegisterValueChangedCallback(HandleToggleBhGizmos);

            if (_btnBhCenter != null) _btnBhCenter.clicked += HandleCenterBlackHoleClicked;
            if (_btnPause != null) _btnPause.clicked += HandlePauseClicked;
            if (_btnReset != null) _btnReset.clicked += HandleResetClicked;
            if (_btnBenchmark != null) _btnBenchmark.clicked += HandleBenchmarkClicked;
            if (_btnOpenBenchmarkFolder != null) _btnOpenBenchmarkFolder.clicked += HandleOpenBenchmarkFolderClicked;
            if (_btnCloseModal != null) _btnCloseModal.clicked += HandleCloseModalClicked;

            if (_btnCount100 != null) _btnCount100.clicked += HandleCount100;
            if (_btnCount500 != null) _btnCount500.clicked += HandleCount500;
            if (_btnCount1000 != null) _btnCount1000.clicked += HandleCount1000;
            if (_btnCount5000 != null) _btnCount5000.clicked += HandleCount5000;
            if (_btnCount10000 != null) _btnCount10000.clicked += HandleCount10000;
            if (_btnCount20000 != null) _btnCount20000.clicked += HandleCount20000;

            if (_btnCell2r != null) _btnCell2r.clicked += HandleCell2r;
            if (_btnCell3r != null) _btnCell3r.clicked += HandleCell3r;
            if (_btnCell4r != null) _btnCell4r.clicked += HandleCell4r;
        }

        private void UnregisterCallbacks()
        {
            if (_simulator != null)
            {
                _simulator.OnMetricsUpdated -= HandleMetricsUpdated;
                _simulator.OnSelectionChanged -= HandleSelectionChanged;
                _simulator.OnBlackHolePositionChanged -= HandleBlackHolePositionChanged;
            }

            if (_benchmarkRunner != null)
            {
                _benchmarkRunner.OnBenchmarkProgress -= HandleBenchmarkProgress;
                _benchmarkRunner.OnBenchmarkCompleted -= HandleBenchmarkCompleted;
            }

            _leftPanel?.UnregisterCallback<PointerEnterEvent>(HandlePanelPointerEnter);
            _leftPanel?.UnregisterCallback<PointerLeaveEvent>(HandlePanelPointerLeave);
            _rightPanel?.UnregisterCallback<PointerEnterEvent>(HandlePanelPointerEnter);
            _rightPanel?.UnregisterCallback<PointerLeaveEvent>(HandlePanelPointerLeave);
            _benchmarkModal?.UnregisterCallback<PointerEnterEvent>(HandlePanelPointerEnter);
            _benchmarkModal?.UnregisterCallback<PointerLeaveEvent>(HandlePanelPointerLeave);

            _dropdownMode?.UnregisterValueChangedCallback(HandleModeChanged);
            _dropdownDistribution?.UnregisterValueChangedCallback(HandleDistributionChanged);
            _sliderCount?.UnregisterValueChangedCallback(HandleSliderCountChanged);
            _sliderCellMult?.UnregisterValueChangedCallback(HandleSliderCellMultChanged);
            _sliderPlanetRadius?.UnregisterValueChangedCallback(HandleSliderPlanetRadiusChanged);
            _sliderPlanetSpeed?.UnregisterValueChangedCallback(HandleSliderPlanetSpeedChanged);
            _sliderRestitution?.UnregisterValueChangedCallback(HandleSliderRestitutionChanged);
            _sliderSimSpeed?.UnregisterValueChangedCallback(HandleSliderSimSpeedChanged);

            _toggleBhActive?.UnregisterValueChangedCallback(HandleToggleBhActive);
            _toggleBhPlaceMode?.UnregisterValueChangedCallback(HandleToggleBhPlaceMode);
            _toggleBhConsume?.UnregisterValueChangedCallback(HandleToggleBhConsume);
            _sliderBhGravity?.UnregisterValueChangedCallback(HandleSliderBhGravityChanged);
            _sliderBhSpin?.UnregisterValueChangedCallback(HandleSliderBhSpinChanged);
            _sliderBhDamping?.UnregisterValueChangedCallback(HandleSliderBhDampingChanged);
            _sliderBhCoreRadius?.UnregisterValueChangedCallback(HandleSliderBhCoreRadiusChanged);
            _sliderBhPullRadius?.UnregisterValueChangedCallback(HandleSliderBhPullRadiusChanged);
            _sliderBhPosX?.UnregisterValueChangedCallback(HandleSliderBhPosXChanged);
            _sliderBhPosY?.UnregisterValueChangedCallback(HandleSliderBhPosYChanged);

            _toggleGrid?.UnregisterValueChangedCallback(HandleToggleGrid);
            _toggleOccupied?.UnregisterValueChangedCallback(HandleToggleOccupied);
            _toggleCollisions?.UnregisterValueChangedCallback(HandleToggleCollisions);
            _toggleNeighbors?.UnregisterValueChangedCallback(HandleToggleNeighbors);
            _toggleBhGizmos?.UnregisterValueChangedCallback(HandleToggleBhGizmos);

            if (_btnBhCenter != null) _btnBhCenter.clicked -= HandleCenterBlackHoleClicked;
            if (_btnPause != null) _btnPause.clicked -= HandlePauseClicked;
            if (_btnReset != null) _btnReset.clicked -= HandleResetClicked;
            if (_btnBenchmark != null) _btnBenchmark.clicked -= HandleBenchmarkClicked;
            if (_btnOpenBenchmarkFolder != null) _btnOpenBenchmarkFolder.clicked -= HandleOpenBenchmarkFolderClicked;
            if (_btnCloseModal != null) _btnCloseModal.clicked -= HandleCloseModalClicked;

            if (_btnCount100 != null) _btnCount100.clicked -= HandleCount100;
            if (_btnCount500 != null) _btnCount500.clicked -= HandleCount500;
            if (_btnCount1000 != null) _btnCount1000.clicked -= HandleCount1000;
            if (_btnCount5000 != null) _btnCount5000.clicked -= HandleCount5000;
            if (_btnCount10000 != null) _btnCount10000.clicked -= HandleCount10000;
            if (_btnCount20000 != null) _btnCount20000.clicked -= HandleCount20000;

            if (_btnCell2r != null) _btnCell2r.clicked -= HandleCell2r;
            if (_btnCell3r != null) _btnCell3r.clicked -= HandleCell3r;
            if (_btnCell4r != null) _btnCell4r.clicked -= HandleCell4r;
        }

        private void HandleMetricsUpdated(SimulationMetrics m)
        {
            if (_valFps != null) _valFps.text = $"{m.fps:F0} FPS";
            if (_valParticles != null) _valParticles.text = m.totalParticles.ToString();
            if (_valCandidates != null) _valCandidates.text = m.candidatePairsCount.ToString("N0");
            if (_valCollisions != null) _valCollisions.text = m.actualCollisionsCount.ToString("N0");

            long bruteTotal = (long)m.totalParticles * (m.totalParticles - 1) / 2;
            double reduction = bruteTotal > 0 ? (1.0 - (double)m.candidatePairsCount / bruteTotal) * 100.0 : 0.0;
            if (_valReduction != null) _valReduction.text = $"{reduction:F1}%";

            if (_valGridBuild != null) _valGridBuild.text = $"{m.gridBuildTimeMs:F3} ms";
            if (_valNeighborBuild != null) _valNeighborBuild.text = $"{m.neighborBuildTimeMs:F3} ms";
            if (_valCpuGpu != null) _valCpuGpu.text = $"{m.cpuToGpuTransferMs:F3} ms";
            if (_valShader != null) _valShader.text = $"{m.computeShaderTimeMs:F3} ms";
            if (_valGpuCpu != null) _valGpuCpu.text = $"{m.gpuToCpuTransferMs:F3} ms";
            if (_valTotalCollision != null) _valTotalCollision.text = $"{m.totalProcessingTimeMs:F3} ms";
            if (_valFrameTime != null) _valFrameTime.text = $"{m.frameTimeMs:F3} ms";

            if (_valCells != null) _valCells.text = $"{m.occupiedCellsCount} / {m.totalCellsCount}";
            if (_valMaxCell != null) _valMaxCell.text = m.maxParticlesInCell.ToString();

            if (_valBhPos != null) _valBhPos.text = $"({m.blackHolePosition.x:F1}, {m.blackHolePosition.y:F1})";
            if (_valBhCaptured != null) _valBhCaptured.text = $"{m.planetsInPullRadius} / {m.planetsInCoreZone}";
            if (_valBhSwallowed != null) _valBhSwallowed.text = m.planetsSwallowedCount.ToString();

            _toggleBhActive?.SetValueWithoutNotify(m.blackHoleEnabled);

            if (_topCollapsePanel != null)
            {
                _topCollapsePanel.style.display = _simulator != null && _simulator.ActiveCollisionMode != CollisionMode.BruteForceCpu
                    ? DisplayStyle.Flex
                    : DisplayStyle.None;
            }

            float loadClamped = Mathf.Clamp(m.clusteringLoadPercent, 0f, 100f);
            if (_valCollapseLoad != null) _valCollapseLoad.text = $"{loadClamped:F1}%";
            if (_collapseBarFill != null) _collapseBarFill.style.width = Length.Percent(loadClamped);

            if (_valBhState != null)
            {
                if (m.gridRegime == GridRegimeState.Collapsed)
                {
                    _valBhState.text = "Colapso O(N²)";
                }
                else if (m.gridRegime == GridRegimeState.HighDensity)
                {
                    _valBhState.text = "Alta Densidade";
                }
                else
                {
                    _valBhState.text = "Estável (Espalhado)";
                }
            }
        }

        private void HandleBlackHolePositionChanged(Vector2 pos)
        {
            _sliderBhPosX?.SetValueWithoutNotify(pos.x);
            _sliderBhPosY?.SetValueWithoutNotify(pos.y);
            if (_valBhPos != null)
            {
                _valBhPos.text = $"({pos.x:F1}, {pos.y:F1})";
            }
        }

        private void HandleSelectionChanged(int index)
        {
            if (_lblSelection == null || _simulator == null)
            {
                return;
            }

            if (index < 0 || index >= _simulator.ParticleCount)
            {
                _lblSelection.text = string.Empty;
                _lblSelection.style.display = DisplayStyle.None;
                return;
            }

            ParticleData p = _simulator.Particles[index];
            int cell = _simulator.Engine.Grid.TotalCells > 0 ? _simulator.Engine.Grid.GetCellIndex(p.position) : -1;
            float distToHole = Vector2.Distance(p.position, _simulator.BlackHolePosition);
            _lblSelection.style.display = DisplayStyle.Flex;
            _lblSelection.text = $"ID: #{p.id} | Célula: {cell} | r={p.radius:F2}\nPos: ({p.position.x:F2}, {p.position.y:F2}) | Vel: {p.velocity.magnitude:F2} | d(BN): {distToHole:F2}";
        }

        private void HandlePanelPointerEnter(PointerEnterEvent evt)
        {
            _hoveredPanelCount++;
            _simulator?.SetPointerOverUi(_hoveredPanelCount > 0);
        }

        private void HandlePanelPointerLeave(PointerLeaveEvent evt)
        {
            _hoveredPanelCount = Mathf.Max(0, _hoveredPanelCount - 1);
            _simulator?.SetPointerOverUi(_hoveredPanelCount > 0);
        }

        private void HandleModeChanged(ChangeEvent<string> evt)
        {
            if (_simulator != null && _dropdownMode != null && _dropdownMode.index >= 0)
            {
                _simulator.SetCollisionMode((CollisionMode)_dropdownMode.index);
            }
        }

        private void HandleDistributionChanged(ChangeEvent<string> evt)
        {
            if (_simulator != null && _dropdownDistribution != null && _dropdownDistribution.index >= 0)
            {
                _simulator.SetDistributionMode((DistributionMode)_dropdownDistribution.index);
                _toggleBhActive?.SetValueWithoutNotify(_simulator.BlackHoleEnabled);
            }
        }

        private void HandleSliderCountChanged(ChangeEvent<int> evt) => _simulator?.SetParticleCount(evt.newValue);
        private void HandleSliderCellMultChanged(ChangeEvent<float> evt) => _simulator?.SetCellRadiusMultiplier(evt.newValue);
        private void HandleSliderPlanetRadiusChanged(ChangeEvent<float> evt) => _simulator?.SetParticleRadius(evt.newValue);
        private void HandleSliderPlanetSpeedChanged(ChangeEvent<float> evt) => _simulator?.SetBaseSpeed(evt.newValue);
        private void HandleSliderRestitutionChanged(ChangeEvent<float> evt) => _simulator?.SetPlanetRestitution(evt.newValue);
        private void HandleSliderSimSpeedChanged(ChangeEvent<float> evt) => _simulator?.SetSimulationSpeed(evt.newValue);

        private void HandleToggleBhActive(ChangeEvent<bool> evt) => _simulator?.SetBlackHoleEnabled(evt.newValue);
        private void HandleToggleBhPlaceMode(ChangeEvent<bool> evt) => _simulator?.SetPlaceBlackHoleWithLeftClick(evt.newValue);
        private void HandleToggleBhConsume(ChangeEvent<bool> evt) => _simulator?.SetConsumeAndRespawnPlanets(evt.newValue);
        private void HandleSliderBhGravityChanged(ChangeEvent<float> evt) => _simulator?.SetBlackHoleGravity(evt.newValue);
        private void HandleSliderBhSpinChanged(ChangeEvent<float> evt) => _simulator?.SetOrbitalSpinStrength(evt.newValue);
        private void HandleSliderBhDampingChanged(ChangeEvent<float> evt) => _simulator?.SetOrbitalDamping(evt.newValue);

        private void HandleSliderBhCoreRadiusChanged(ChangeEvent<float> evt)
        {
            if (_simulator == null) return;
            _simulator.SetBlackHoleCoreRadius(evt.newValue);
            _sliderBhPullRadius?.SetValueWithoutNotify(_simulator.BlackHolePullRadius);
        }

        private void HandleSliderBhPullRadiusChanged(ChangeEvent<float> evt) => _simulator?.SetBlackHolePullRadius(evt.newValue);

        private void HandleSliderBhPosXChanged(ChangeEvent<float> evt)
        {
            if (_simulator == null) return;
            _simulator.SetBlackHolePosition(new Vector2(evt.newValue, _simulator.BlackHolePosition.y));
        }

        private void HandleSliderBhPosYChanged(ChangeEvent<float> evt)
        {
            if (_simulator == null) return;
            _simulator.SetBlackHolePosition(new Vector2(_simulator.BlackHolePosition.x, evt.newValue));
        }

        private void HandleCenterBlackHoleClicked() => _simulator?.CenterBlackHole();

        private void HandleToggleGrid(ChangeEvent<bool> evt) { if (_renderer != null) _renderer.ShowGrid = evt.newValue; }
        private void HandleToggleOccupied(ChangeEvent<bool> evt) { if (_renderer != null) _renderer.ShowOccupiedCells = evt.newValue; }
        private void HandleToggleCollisions(ChangeEvent<bool> evt) { if (_renderer != null) _renderer.HighlightCollisions = evt.newValue; }
        private void HandleToggleNeighbors(ChangeEvent<bool> evt) { if (_renderer != null) _renderer.ShowSelectedNeighbors = evt.newValue; }
        private void HandleToggleBhGizmos(ChangeEvent<bool> evt) { if (_renderer != null) _renderer.ShowBlackHoleGizmos = evt.newValue; }

        private void HandlePauseClicked()
        {
            if (_simulator == null) return;
            _simulator.SetPaused(!_simulator.IsPaused);
            UpdatePauseButtonText();
        }

        private void HandleResetClicked() => _simulator?.ResetSimulation();

        private void HandleBenchmarkClicked()
        {
            if (_benchmarkRunner == null || _benchmarkRunner.IsRunning) return;
            if (_benchmarkProgress != null)
            {
                _benchmarkProgress.style.display = DisplayStyle.Flex;
                _benchmarkProgress.value = 0f;
            }
            if (_btnBenchmark != null) _btnBenchmark.SetEnabled(false);
            _benchmarkRunner.StartFullBenchmark();
        }

        private void HandleBenchmarkProgress(float progress, string status)
        {
            if (_benchmarkProgress != null) _benchmarkProgress.value = progress;
            if (_lblBenchmarkStatus != null) _lblBenchmarkStatus.text = status;
        }

        private void HandleBenchmarkCompleted(List<BenchmarkRow> rows, string summary, string csvPath)
        {
            _lastBenchmarkFolderPath = !string.IsNullOrEmpty(csvPath) ? Path.GetDirectoryName(csvPath) : null;
            if (_benchmarkProgress != null) _benchmarkProgress.style.display = DisplayStyle.None;
            if (_btnBenchmark != null) _btnBenchmark.SetEnabled(true);
            if (_lblBenchmarkStatus != null) _lblBenchmarkStatus.text = string.Empty;
            if (_lblBenchmarkSummary != null) _lblBenchmarkSummary.text = summary;
            if (_benchmarkModal != null) _benchmarkModal.style.display = DisplayStyle.Flex;
        }

        private void HandleOpenBenchmarkFolderClicked()
        {
            if (string.IsNullOrEmpty(_lastBenchmarkFolderPath))
            {
                return;
            }

            Application.OpenURL("file://" + _lastBenchmarkFolderPath);
        }

        private void HandleCloseModalClicked()
        {
            if (_benchmarkModal != null) _benchmarkModal.style.display = DisplayStyle.None;
            _hoveredPanelCount = 0;
            _simulator?.SetPointerOverUi(false);
        }

        private void UpdatePauseButtonText()
        {
            if (_btnPause == null || _simulator == null) return;
            _btnPause.text = _simulator.IsPaused ? "Continuar" : "Pausar";
        }

        private void SetCountPreset(int count)
        {
            _sliderCount?.SetValueWithoutNotify(count);
            _simulator?.SetParticleCount(count);
        }

        private void SetCellMultiplierPreset(float mult)
        {
            _sliderCellMult?.SetValueWithoutNotify(mult);
            _simulator?.SetCellRadiusMultiplier(mult);
        }

        private void HandleCount100() => SetCountPreset(100);
        private void HandleCount500() => SetCountPreset(500);
        private void HandleCount1000() => SetCountPreset(1000);
        private void HandleCount5000() => SetCountPreset(5000);
        private void HandleCount10000() => SetCountPreset(10000);
        private void HandleCount20000() => SetCountPreset(20000);

        private void HandleCell2r() => SetCellMultiplierPreset(2f);
        private void HandleCell3r() => SetCellMultiplierPreset(3f);
        private void HandleCell4r() => SetCellMultiplierPreset(4f);
    }
}
