using System;
using UnityEngine;

namespace ParticleSim
{
    public enum CollisionMode
    {
        BruteForceCpu = 0,
        UniformGridCpu = 1,
        UniformGridGpu = 2
    }

    public enum DistributionMode
    {
        Uniform = 0,
        Clustered = 1,
        BlackHoleCollapse = 2,
        Sparse = 3
    }

    public enum GridRegimeState
    {
        Dispersed = 0,
        Moderate = 1,
        HighDensity = 2,
        Critical = 3,
        Collapsed = 4
    }

    [Serializable]
    public struct ParticleData
    {
        public int id;
        public Vector2 position;
        public Vector2 velocity;
        public float radius;
        public float mass;
        public int planetPaletteIndex;
        public float visualScale;
    }

    [Serializable]
    public struct CollisionPair
    {
        public int indexA;
        public int indexB;
    }

    [Serializable]
    public struct SimulationMetrics
    {
        public int totalParticles;
        public long candidatePairsCount;
        public int actualCollisionsCount;
        public double gridBuildTimeMs;
        public double neighborBuildTimeMs;
        public double cpuToGpuTransferMs;
        public double computeShaderTimeMs;
        public double gpuToCpuTransferMs;
        public double collisionDetectionTimeMs;
        public double physicsResolutionTimeMs;
        public double totalProcessingTimeMs;
        public double frameTimeMs;
        public float fps;
        public int occupiedCellsCount;
        public int totalCellsCount;
        public int maxParticlesInCell;
        public bool blackHoleEnabled;
        public Vector2 blackHolePosition;
        public int planetsInPullRadius;
        public int planetsInCoreZone;
        public int planetsSwallowedCount;
        public float averageDistanceToBlackHole;
        public float clusteringLoadPercent;
        public GridRegimeState gridRegime;
    }
}
