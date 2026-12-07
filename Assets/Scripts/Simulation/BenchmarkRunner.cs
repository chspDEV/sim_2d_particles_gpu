using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Serialization;

namespace ParticleSim
{
    [Serializable]
    public struct BenchmarkRow
    {
        public string groupName;
        public CollisionMode mode;
        public DistributionMode distribution;
        public int particleCount;
        public float cellMultiplier;
        public int occupiedCells;
        public int maxParticlesInCell;
        public long candidatePairs;
        public int actualCollisions;
        public double gridBuildMeanMs;
        public double neighborBuildMeanMs;
        public double cpuToGpuMeanMs;
        public double computeShaderMeanMs;
        public double gpuToCpuMeanMs;
        public double detectionMeanMs;
        public double totalMeanMs;
        public double totalStdDevMs;
        public bool validatedOk;
    }

    [DisallowMultipleComponent]
    [AddComponentMenu("ParticleSim/Benchmark Runner")]
    public sealed class BenchmarkRunner : MonoBehaviour
    {
        [Header("Referências")]
        [Tooltip("Referência ao simulador 2D de planetas e buraco negro.")]
        [SerializeField] private ParticleSimulator2D _simulator;

        [Header("Configuração do Benchmark")]
        [Tooltip("Número de repetições por cenário para cálculo de média e desvio padrão.")]
        [Range(1, 20)]
        [SerializeField] private int _iterationsPerScenario = 5;

        [FormerlySerializedAs("_swarmWarmupSteps")]
        [Tooltip("Passos de simulação gravitacional antes de medir o cenário de colapso no Buraco Negro.")]
        [Range(0, 240)]
        [SerializeField] private int _collapseWarmupSteps = 75;

        private readonly List<BenchmarkRow> _results = new List<BenchmarkRow>();
        private bool _isRunning;

        public event Action<float, string> OnBenchmarkProgress;
        public event Action<List<BenchmarkRow>, string, string> OnBenchmarkCompleted;

        public bool IsRunning => _isRunning;
        public IReadOnlyList<BenchmarkRow> Results => _results;

        private void Reset()
        {
            TryGetComponent(out _simulator);
            _iterationsPerScenario = 5;
            _collapseWarmupSteps = 75;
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
        }

        [ContextMenu("Executar Benchmark Completo")]
        public async void StartFullBenchmark()
        {
            if (_isRunning || _simulator == null)
            {
                return;
            }

            _isRunning = true;
            _results.Clear();

            CollisionMode savedMode = _simulator.ActiveCollisionMode;
            DistributionMode savedDist = _simulator.ActiveDistributionMode;
            int savedCount = _simulator.ParticleCount;
            float savedCellMult = _simulator.CellRadiusMultiplier;
            bool savedPaused = _simulator.IsPaused;
            bool savedBhEnabled = _simulator.BlackHoleEnabled;
            Vector2 savedBhPos = _simulator.BlackHolePosition;
            float savedGravity = _simulator.BlackHoleGravity;
            float savedSpin = _simulator.OrbitalSpinStrength;
            float savedDamping = _simulator.OrbitalDamping;
            bool savedConsume = _simulator.ConsumeAndRespawnPlanets;

            _simulator.SetBenchmarkRunning(true);

            try
            {
                _simulator.SetBlackHolePosition(Vector2.zero);
                _simulator.SetConsumeAndRespawnPlanets(false);
                _simulator.SetBlackHoleGravity(42f);
                _simulator.SetOrbitalSpinStrength(4.5f);
                _simulator.SetOrbitalDamping(0.65f);

                int[] counts = { 100, 500, 1000, 5000, 10000, 20000 };
                DistributionMode[] mainDists = { DistributionMode.Uniform, DistributionMode.BlackHoleCollapse };
                CollisionMode[] modes = { CollisionMode.BruteForceCpu, CollisionMode.UniformGridCpu, CollisionMode.UniformGridGpu };
                float[] cellMults = { 2f, 3f, 4f };
                int[] collapseStages = { 0, 25, 60, 110, 170 };

                int totalSteps =
                    (counts.Length * mainDists.Length * modes.Length) +
                    (mainDists.Length * cellMults.Length * 2) +
                    2 +
                    (collapseStages.Length * modes.Length);
                int currentStep = 0;

                foreach (DistributionMode dist in mainDists)
                {
                    foreach (int count in counts)
                    {
                        _simulator.SetSimulationParameters(count, CollisionMode.UniformGridGpu, dist, 2f, true);

                        if (dist == DistributionMode.BlackHoleCollapse)
                        {
                            for (int w = 0; w < _collapseWarmupSteps; w++)
                            {
                                _simulator.StepFrame(0.016f);
                            }
                        }
                        else
                        {
                            _simulator.StepFrame(0.016f);
                        }

                        foreach (CollisionMode mode in modes)
                        {
                            currentStep++;
                            OnBenchmarkProgress?.Invoke((float)currentStep / totalSteps, $"{dist} | N={count} | {mode}");

                            int iters = (mode == CollisionMode.BruteForceCpu && count >= 20000) ? 1 : _iterationsPerScenario;
                            _results.Add(RunScenario("E1-E6", mode, dist, count, 2f, iters));

                            await Awaitable.NextFrameAsync(destroyCancellationToken);
                        }
                    }
                }

                foreach (DistributionMode dist in mainDists)
                {
                    _simulator.SetSimulationParameters(5000, CollisionMode.UniformGridGpu, dist, 2f, true);
                    if (dist == DistributionMode.BlackHoleCollapse)
                    {
                        for (int w = 0; w < _collapseWarmupSteps; w++)
                        {
                            _simulator.StepFrame(0.016f);
                        }
                    }
                    else
                    {
                        _simulator.StepFrame(0.016f);
                    }

                    foreach (float mult in cellMults)
                    {
                        foreach (CollisionMode mode in new[] { CollisionMode.UniformGridCpu, CollisionMode.UniformGridGpu })
                        {
                            currentStep++;
                            OnBenchmarkProgress?.Invoke((float)currentStep / totalSteps, $"Cell {mult}r | {dist} | {mode}");
                            _results.Add(RunScenario($"Cell-{mult}r", mode, dist, 5000, mult, _iterationsPerScenario));
                            await Awaitable.NextFrameAsync(destroyCancellationToken);
                        }
                    }
                }

                foreach (DistributionMode extraDist in new[] { DistributionMode.Clustered, DistributionMode.Sparse })
                {
                    currentStep++;
                    OnBenchmarkProgress?.Invoke((float)currentStep / totalSteps, $"{extraDist} | N=5000");
                    _simulator.SetSimulationParameters(5000, CollisionMode.UniformGridGpu, extraDist, 2f, true);
                    _simulator.StepFrame(0.016f);
                    _results.Add(RunScenario("Dist-5000", CollisionMode.UniformGridCpu, extraDist, 5000, 2f, _iterationsPerScenario));
                    _results.Add(RunScenario("Dist-5000", CollisionMode.UniformGridGpu, extraDist, 5000, 2f, _iterationsPerScenario));
                    await Awaitable.NextFrameAsync(destroyCancellationToken);
                }

                _simulator.SetSimulationParameters(5000, CollisionMode.UniformGridGpu, DistributionMode.BlackHoleCollapse, 2f, true);
                int accumulatedFrames = 0;
                foreach (int targetFrame in collapseStages)
                {
                    while (accumulatedFrames < targetFrame)
                    {
                        _simulator.StepFrame(0.016f);
                        accumulatedFrames++;
                    }

                    foreach (CollisionMode mode in modes)
                    {
                        currentStep++;
                        string stageTag = $"Collapse-T{targetFrame}";
                        OnBenchmarkProgress?.Invoke((float)currentStep / totalSteps, $"{stageTag} | N=5000 | {mode}");
                        _results.Add(RunScenario(stageTag, mode, DistributionMode.BlackHoleCollapse, 5000, 2f, _iterationsPerScenario));
                        await Awaitable.NextFrameAsync(destroyCancellationToken);
                    }
                }

                string csvPath = ExportCsv();
                string summary = BuildTextSummary(csvPath);
                OnBenchmarkCompleted?.Invoke(_results, summary, csvPath);
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                _simulator.SetBlackHolePosition(savedBhPos);
                _simulator.SetBlackHoleGravity(savedGravity);
                _simulator.SetOrbitalSpinStrength(savedSpin);
                _simulator.SetOrbitalDamping(savedDamping);
                _simulator.SetConsumeAndRespawnPlanets(savedConsume);
                _simulator.SetBenchmarkRunning(false);
                _simulator.SetSimulationParameters(savedCount, savedMode, savedDist, savedCellMult, true);
                _simulator.SetBlackHoleEnabled(savedBhEnabled);
                _simulator.SetPaused(savedPaused);
                _isRunning = false;
            }
        }

        private BenchmarkRow RunScenario(
            string groupName,
            CollisionMode mode,
            DistributionMode dist,
            int count,
            float cellMult,
            int iterations)
        {
            _simulator.StepCollisionOnlyForBenchmark(mode, cellMult);

            double sumGrid = 0;
            double sumNeighbor = 0;
            double sumCpuGpu = 0;
            double sumShader = 0;
            double sumGpuCpu = 0;
            double sumDetect = 0;
            double[] totals = new double[iterations];
            long candidates = 0;
            int collisions = 0;
            int occupiedCells = 0;
            int maxInCell = 0;

            for (int it = 0; it < iterations; it++)
            {
                SimulationMetrics m = _simulator.StepCollisionOnlyForBenchmark(mode, cellMult);
                sumGrid += m.gridBuildTimeMs;
                sumNeighbor += m.neighborBuildTimeMs;
                sumCpuGpu += m.cpuToGpuTransferMs;
                sumShader += m.computeShaderTimeMs;
                sumGpuCpu += m.gpuToCpuTransferMs;
                sumDetect += m.collisionDetectionTimeMs;
                totals[it] = m.totalProcessingTimeMs;
                candidates = m.candidatePairsCount;
                collisions = m.actualCollisionsCount;
                occupiedCells = m.occupiedCellsCount;
                maxInCell = m.maxParticlesInCell;
            }

            double meanTotal = 0;
            for (int it = 0; it < iterations; it++)
            {
                meanTotal += totals[it];
            }
            meanTotal /= iterations;

            double variance = 0;
            for (int it = 0; it < iterations; it++)
            {
                double d = totals[it] - meanTotal;
                variance += d * d;
            }
            double stdDev = iterations > 1 ? Math.Sqrt(variance / (iterations - 1)) : 0.0;

            bool validated = true;
            if (count <= 5000 && mode != CollisionMode.BruteForceCpu)
            {
                validated = _simulator.Engine.ValidateAgainstBruteForce(_simulator.Particles, count, _simulator.ParticleRadius);
            }

            return new BenchmarkRow
            {
                groupName = groupName,
                mode = mode,
                distribution = dist,
                particleCount = count,
                cellMultiplier = cellMult,
                occupiedCells = occupiedCells,
                maxParticlesInCell = maxInCell,
                candidatePairs = candidates,
                actualCollisions = collisions,
                gridBuildMeanMs = sumGrid / iterations,
                neighborBuildMeanMs = sumNeighbor / iterations,
                cpuToGpuMeanMs = sumCpuGpu / iterations,
                computeShaderMeanMs = sumShader / iterations,
                gpuToCpuMeanMs = sumGpuCpu / iterations,
                detectionMeanMs = sumDetect / iterations,
                totalMeanMs = meanTotal,
                totalStdDevMs = stdDev,
                validatedOk = validated
            };
        }

        private string ExportCsv()
        {
            string dir = Path.Combine(Application.persistentDataPath, "BenchmarkResults");
            Directory.CreateDirectory(dir);
            string fileName = $"benchmark_blackhole_{DateTime.Now:yyyyMMdd_HHmmss}.csv";
            string fullPath = Path.Combine(dir, fileName);

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Group,Mode,Distribution,Planets,CellMult,OccupiedCells,MaxInCell,CandidatePairs,ActualCollisions,GridBuildMs,NeighborBuildMs,CpuToGpuMs,ComputeShaderMs,GpuToCpuMs,DetectionMs,TotalMeanMs,TotalStdDevMs,Validated");

            CultureInfo inv = CultureInfo.InvariantCulture;
            foreach (BenchmarkRow r in _results)
            {
                sb.AppendLine(string.Format(inv,
                    "{0},{1},{2},{3},{4:F1},{5},{6},{7},{8},{9:F4},{10:F4},{11:F4},{12:F4},{13:F4},{14:F4},{15:F4},{16:F4},{17}",
                    r.groupName, r.mode, r.distribution, r.particleCount, r.cellMultiplier,
                    r.occupiedCells, r.maxParticlesInCell, r.candidatePairs, r.actualCollisions,
                    r.gridBuildMeanMs, r.neighborBuildMeanMs, r.cpuToGpuMeanMs, r.computeShaderMeanMs, r.gpuToCpuMeanMs,
                    r.detectionMeanMs, r.totalMeanMs, r.totalStdDevMs, r.validatedOk));
            }

            File.WriteAllText(fullPath, sb.ToString(), Encoding.UTF8);
            return fullPath;
        }

        private string BuildTextSummary(string csvPath)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine($"CSV: {csvPath}");
            sb.AppendLine("--------------------------------------------------------------------------------");
            sb.AppendLine("Group | Dist | N | Cell | MaxCell | Mode | Cand | Col | Total(ms) | Valid");
            sb.AppendLine("--------------------------------------------------------------------------------");

            foreach (BenchmarkRow r in _results)
            {
                sb.AppendLine($"{r.groupName} | {r.distribution} | {r.particleCount} | {r.cellMultiplier:F0}r | {r.maxParticlesInCell} | {r.mode} | {r.candidatePairs} | {r.actualCollisions} | {r.totalMeanMs:F3}±{r.totalStdDevMs:F2} | {(r.validatedOk ? "OK" : "ERR")}");
            }

            return sb.ToString();
        }
    }
}
