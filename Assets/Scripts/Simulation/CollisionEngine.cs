using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

namespace ParticleSim
{
    public sealed class CollisionEngine : IDisposable
    {
        private readonly UniformGrid2D _grid = new UniformGrid2D();
        private readonly Stopwatch _stopwatch = new Stopwatch();
        private readonly List<CollisionPair> _detectedPairs = new List<CollisionPair>(4096);

        private Vector2[] _positionsCache = Array.Empty<Vector2>();
        private int[] _collisionFlagsCache = Array.Empty<int>();
        private bool[] _particleCollidingFlags = Array.Empty<bool>();

        private ComputeBuffer _positionsBuffer;
        private ComputeBuffer _neighborOffsetsBuffer;
        private ComputeBuffer _neighborIndicesBuffer;
        private ComputeBuffer _collisionFlagsBuffer;

        private ComputeShader _computeShader;
        private int _kernelId = -1;

        public UniformGrid2D Grid => _grid;
        public bool[] ParticleCollidingFlags => _particleCollidingFlags;
        public List<CollisionPair> DetectedPairs => _detectedPairs;

        public void SetComputeShader(ComputeShader shader)
        {
            _computeShader = shader;
            _kernelId = _computeShader != null ? _computeShader.FindKernel("CSMain") : -1;
        }

        public SimulationMetrics StepCollisions(
            ParticleData[] particles,
            int count,
            float particleRadius,
            Vector2 boundsMin,
            Vector2 boundsSize,
            float cellSize,
            CollisionMode mode,
            bool resolvePhysics,
            float restitution)
        {
            SimulationMetrics metrics = new SimulationMetrics
            {
                totalParticles = count
            };

            EnsureParticleBuffers(count);
            Array.Clear(_particleCollidingFlags, 0, count);
            _detectedPairs.Clear();

            float diameter = particleRadius * 2f;
            float diameterSq = diameter * diameter;

            if (mode == CollisionMode.BruteForceCpu)
            {
                _stopwatch.Restart();
                long candidates = 0;
                for (int i = 0; i < count; i++)
                {
                    Vector2 posA = particles[i].position;
                    for (int j = i + 1; j < count; j++)
                    {
                        candidates++;
                        Vector2 diff = posA - particles[j].position;
                        if (diff.sqrMagnitude <= diameterSq)
                        {
                            _detectedPairs.Add(new CollisionPair { indexA = i, indexB = j });
                            _particleCollidingFlags[i] = true;
                            _particleCollidingFlags[j] = true;
                        }
                    }
                }
                _stopwatch.Stop();

                metrics.candidatePairsCount = candidates;
                metrics.collisionDetectionTimeMs = _stopwatch.Elapsed.TotalMilliseconds;
                metrics.totalCellsCount = 0;
                metrics.occupiedCellsCount = 0;
                metrics.maxParticlesInCell = 0;
            }
            else if (mode == CollisionMode.UniformGridCpu)
            {
                _stopwatch.Restart();
                _grid.Configure(boundsMin, boundsSize, cellSize);
                _grid.BuildGrid(particles, count);
                _stopwatch.Stop();
                metrics.gridBuildTimeMs = _stopwatch.Elapsed.TotalMilliseconds;

                _stopwatch.Restart();
                _grid.BuildNeighborListCSR(particles, count, particleRadius);
                _stopwatch.Stop();
                metrics.neighborBuildTimeMs = _stopwatch.Elapsed.TotalMilliseconds;

                _stopwatch.Restart();
                int[] offsets = _grid.NeighborOffsets;
                int[] indices = _grid.NeighborIndices;
                for (int i = 0; i < count; i++)
                {
                    Vector2 posA = particles[i].position;
                    int start = offsets[i];
                    int end = offsets[i + 1];
                    for (int k = start; k < end; k++)
                    {
                        int j = indices[k];
                        Vector2 diff = posA - particles[j].position;
                        if (diff.sqrMagnitude <= diameterSq)
                        {
                            _detectedPairs.Add(new CollisionPair { indexA = i, indexB = j });
                            _particleCollidingFlags[i] = true;
                            _particleCollidingFlags[j] = true;
                        }
                    }
                }
                _stopwatch.Stop();

                metrics.candidatePairsCount = _grid.TotalCandidatePairs;
                metrics.collisionDetectionTimeMs = _stopwatch.Elapsed.TotalMilliseconds;
                metrics.totalCellsCount = _grid.TotalCells;
                metrics.occupiedCellsCount = _grid.OccupiedCellsCount;
                metrics.maxParticlesInCell = _grid.MaxParticlesInCell;
            }
            else
            {
                _stopwatch.Restart();
                _grid.Configure(boundsMin, boundsSize, cellSize);
                _grid.BuildGrid(particles, count);
                _stopwatch.Stop();
                metrics.gridBuildTimeMs = _stopwatch.Elapsed.TotalMilliseconds;

                _stopwatch.Restart();
                _grid.BuildNeighborListCSR(particles, count, particleRadius);
                _stopwatch.Stop();
                metrics.neighborBuildTimeMs = _stopwatch.Elapsed.TotalMilliseconds;

                int candidateCount = _grid.TotalCandidatePairs;
                metrics.candidatePairsCount = candidateCount;
                metrics.totalCellsCount = _grid.TotalCells;
                metrics.occupiedCellsCount = _grid.OccupiedCellsCount;
                metrics.maxParticlesInCell = _grid.MaxParticlesInCell;

                if (candidateCount > 0 && _computeShader != null && _kernelId >= 0)
                {
                    EnsureGpuBuffers(count, candidateCount);

                    for (int i = 0; i < count; i++)
                    {
                        _positionsCache[i] = particles[i].position;
                    }

                    _stopwatch.Restart();
                    _positionsBuffer.SetData(_positionsCache, 0, 0, count);
                    _neighborOffsetsBuffer.SetData(_grid.NeighborOffsets, 0, 0, count + 1);
                    _neighborIndicesBuffer.SetData(_grid.NeighborIndices, 0, 0, candidateCount);
                    _stopwatch.Stop();
                    metrics.cpuToGpuTransferMs = _stopwatch.Elapsed.TotalMilliseconds;

                    _stopwatch.Restart();
                    _computeShader.SetInt("_ParticleCount", count);
                    _computeShader.SetFloat("_DiameterSq", diameterSq);
                    _computeShader.SetBuffer(_kernelId, "_Positions", _positionsBuffer);
                    _computeShader.SetBuffer(_kernelId, "_NeighborOffsets", _neighborOffsetsBuffer);
                    _computeShader.SetBuffer(_kernelId, "_NeighborIndices", _neighborIndicesBuffer);
                    _computeShader.SetBuffer(_kernelId, "_CollisionFlags", _collisionFlagsBuffer);

                    int threadGroups = Mathf.CeilToInt(count / 64f);
                    _computeShader.Dispatch(_kernelId, Mathf.Max(1, threadGroups), 1, 1);

                    _stopwatch.Stop();
                    metrics.computeShaderTimeMs = _stopwatch.Elapsed.TotalMilliseconds;

                    _stopwatch.Restart();
                    _collisionFlagsBuffer.GetData(_collisionFlagsCache, 0, 0, candidateCount);
                    _stopwatch.Stop();
                    metrics.gpuToCpuTransferMs = _stopwatch.Elapsed.TotalMilliseconds;

                    int[] offsets = _grid.NeighborOffsets;
                    int[] indices = _grid.NeighborIndices;
                    for (int i = 0; i < count; i++)
                    {
                        int start = offsets[i];
                        int end = offsets[i + 1];
                        for (int k = start; k < end; k++)
                        {
                            if (_collisionFlagsCache[k] != 0)
                            {
                                int j = indices[k];
                                _detectedPairs.Add(new CollisionPair { indexA = i, indexB = j });
                                _particleCollidingFlags[i] = true;
                                _particleCollidingFlags[j] = true;
                            }
                        }
                    }

                    metrics.collisionDetectionTimeMs =
                        metrics.cpuToGpuTransferMs +
                        metrics.computeShaderTimeMs +
                        metrics.gpuToCpuTransferMs;
                }
            }

            metrics.actualCollisionsCount = _detectedPairs.Count;

            if (resolvePhysics && _detectedPairs.Count > 0)
            {
                _stopwatch.Restart();
                ResolveCollisions(particles, diameter, Mathf.Clamp(restitution, 0.05f, 1f));
                _stopwatch.Stop();
                metrics.physicsResolutionTimeMs = _stopwatch.Elapsed.TotalMilliseconds;
            }

            metrics.totalProcessingTimeMs =
                metrics.gridBuildTimeMs +
                metrics.neighborBuildTimeMs +
                metrics.collisionDetectionTimeMs +
                metrics.physicsResolutionTimeMs;

            return metrics;
        }

        public bool ValidateAgainstBruteForce(ParticleData[] particles, int count, float particleRadius)
        {
            float diameterSq = (particleRadius * 2f) * (particleRadius * 2f);
            int bruteForceCollisions = 0;
            for (int i = 0; i < count; i++)
            {
                Vector2 posA = particles[i].position;
                for (int j = i + 1; j < count; j++)
                {
                    if ((posA - particles[j].position).sqrMagnitude <= diameterSq)
                    {
                        bruteForceCollisions++;
                    }
                }
            }

            return bruteForceCollisions == _detectedPairs.Count;
        }

        private void ResolveCollisions(ParticleData[] particles, float diameter, float restitution)
        {
            const float relaxationFactor = 0.8f;

            for (int p = 0; p < _detectedPairs.Count; p++)
            {
                CollisionPair pair = _detectedPairs[p];
                int a = pair.indexA;
                int b = pair.indexB;

                Vector2 delta = particles[b].position - particles[a].position;
                float distSq = delta.sqrMagnitude;
                float dist = Mathf.Sqrt(distSq);

                Vector2 normal;
                if (dist > 0.0001f)
                {
                    normal = delta / dist;
                }
                else
                {
                    float fallbackAngle = ((a * 73 + b * 37) & 255) * 0.02454369f;
                    normal = new Vector2(Mathf.Cos(fallbackAngle), Mathf.Sin(fallbackAngle));
                    dist = 0.0001f;
                }

                float overlap = diameter - dist;
                float invMassA = 1f / Mathf.Max(0.001f, particles[a].mass);
                float invMassB = 1f / Mathf.Max(0.001f, particles[b].mass);
                float invMassSum = invMassA + invMassB;

                if (overlap > 0f)
                {
                    Vector2 correction = normal * ((overlap * relaxationFactor) / invMassSum);
                    particles[a].position -= correction * invMassA;
                    particles[b].position += correction * invMassB;
                }

                Vector2 relVel = particles[b].velocity - particles[a].velocity;
                float velAlongNormal = Vector2.Dot(relVel, normal);
                if (velAlongNormal < 0f)
                {
                    float impulseScalar = -(1f + restitution) * velAlongNormal / invMassSum;
                    Vector2 impulse = impulseScalar * normal;
                    particles[a].velocity -= impulse * invMassA;
                    particles[b].velocity += impulse * invMassB;
                }
            }
        }

        private void EnsureParticleBuffers(int count)
        {
            if (_positionsCache.Length < count)
            {
                int size = Mathf.NextPowerOfTwo(Mathf.Max(256, count));
                _positionsCache = new Vector2[size];
                _particleCollidingFlags = new bool[size];
            }
        }

        private void EnsureGpuBuffers(int particleCount, int candidateCount)
        {
            if (_positionsBuffer == null || _positionsBuffer.count < particleCount)
            {
                _positionsBuffer?.Release();
                _positionsBuffer = new ComputeBuffer(Mathf.NextPowerOfTwo(Mathf.Max(256, particleCount)), sizeof(float) * 2);
            }

            if (_neighborOffsetsBuffer == null || _neighborOffsetsBuffer.count < particleCount + 1)
            {
                _neighborOffsetsBuffer?.Release();
                _neighborOffsetsBuffer = new ComputeBuffer(Mathf.NextPowerOfTwo(Mathf.Max(256, particleCount + 1)), sizeof(int));
            }

            int requiredCandidateCap = Mathf.NextPowerOfTwo(Mathf.Max(1024, candidateCount));
            if (_neighborIndicesBuffer == null || _neighborIndicesBuffer.count < candidateCount)
            {
                _neighborIndicesBuffer?.Release();
                _neighborIndicesBuffer = new ComputeBuffer(requiredCandidateCap, sizeof(int));
            }

            if (_collisionFlagsBuffer == null || _collisionFlagsBuffer.count < candidateCount)
            {
                _collisionFlagsBuffer?.Release();
                _collisionFlagsBuffer = new ComputeBuffer(requiredCandidateCap, sizeof(int));
            }

            if (_collisionFlagsCache.Length < candidateCount)
            {
                _collisionFlagsCache = new int[requiredCandidateCap];
            }
        }

        public void Dispose()
        {
            _positionsBuffer?.Release();
            _neighborOffsetsBuffer?.Release();
            _neighborIndicesBuffer?.Release();
            _collisionFlagsBuffer?.Release();

            _positionsBuffer = null;
            _neighborOffsetsBuffer = null;
            _neighborIndicesBuffer = null;
            _collisionFlagsBuffer = null;
        }
    }
}
