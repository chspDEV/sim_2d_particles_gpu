using System;
using UnityEngine;

namespace ParticleSim
{
    public sealed class UniformGrid2D
    {
        private int _cols;
        private int _rows;
        private int _totalCells;
        private float _cellSize;
        private Vector2 _boundsMin;
        private Vector2 _boundsSize;

        private int[] _cellCounts = Array.Empty<int>();
        private int[] _cellOffsets = Array.Empty<int>();
        private int[] _cellWriteHeads = Array.Empty<int>();
        private int[] _sortedParticleIndices = Array.Empty<int>();
        private int[] _particleCellIndices = Array.Empty<int>();

        private int[] _neighborOffsets = Array.Empty<int>();
        private int[] _neighborIndices = Array.Empty<int>();
        private int _totalCandidatePairs;

        public int Cols => _cols;
        public int Rows => _rows;
        public int TotalCells => _totalCells;
        public float CellSize => _cellSize;
        public Vector2 BoundsMin => _boundsMin;
        public Vector2 BoundsSize => _boundsSize;
        public int[] CellCounts => _cellCounts;
        public int[] CellOffsets => _cellOffsets;
        public int[] SortedParticleIndices => _sortedParticleIndices;
        public int[] ParticleCellIndices => _particleCellIndices;
        public int[] NeighborOffsets => _neighborOffsets;
        public int[] NeighborIndices => _neighborIndices;
        public int TotalCandidatePairs => _totalCandidatePairs;

        public int OccupiedCellsCount { get; private set; }
        public int MaxParticlesInCell { get; private set; }

        public void Configure(Vector2 boundsMin, Vector2 boundsSize, float cellSize)
        {
            _boundsMin = boundsMin;
            _boundsSize = new Vector2(Mathf.Max(0.1f, boundsSize.x), Mathf.Max(0.1f, boundsSize.y));
            _cellSize = Mathf.Max(0.05f, cellSize);

            _cols = Mathf.Max(1, Mathf.CeilToInt(_boundsSize.x / _cellSize));
            _rows = Mathf.Max(1, Mathf.CeilToInt(_boundsSize.y / _cellSize));
            _totalCells = _cols * _rows;

            if (_cellCounts.Length < _totalCells)
            {
                _cellCounts = new int[_totalCells];
                _cellOffsets = new int[_totalCells + 1];
                _cellWriteHeads = new int[_totalCells];
            }
        }

        public void BuildGrid(ParticleData[] particles, int count)
        {
            EnsureParticleCapacity(count);

            Array.Clear(_cellCounts, 0, _totalCells);

            for (int i = 0; i < count; i++)
            {
                int cellIndex = GetCellIndex(particles[i].position);
                _particleCellIndices[i] = cellIndex;
                _cellCounts[cellIndex]++;
            }

            int runningOffset = 0;
            int occupied = 0;
            int maxInCell = 0;

            for (int c = 0; c < _totalCells; c++)
            {
                int cellCount = _cellCounts[c];
                _cellOffsets[c] = runningOffset;
                _cellWriteHeads[c] = runningOffset;
                runningOffset += cellCount;

                if (cellCount > 0)
                {
                    occupied++;
                    if (cellCount > maxInCell)
                    {
                        maxInCell = cellCount;
                    }
                }
            }

            _cellOffsets[_totalCells] = runningOffset;
            OccupiedCellsCount = occupied;
            MaxParticlesInCell = maxInCell;

            for (int i = 0; i < count; i++)
            {
                int cellIndex = _particleCellIndices[i];
                int dest = _cellWriteHeads[cellIndex]++;
                _sortedParticleIndices[dest] = i;
            }
        }

        public void BuildNeighborListCSR(ParticleData[] particles, int count, float particleRadius)
        {
            EnsureParticleCapacity(count);

            int searchRadiusCells = Mathf.Max(1, Mathf.CeilToInt((2f * particleRadius) / _cellSize));
            int pairWriteCursor = 0;

            for (int i = 0; i < count; i++)
            {
                _neighborOffsets[i] = pairWriteCursor;
                GetCellCoords(particles[i].position, out int cx, out int cy);

                int minX = Mathf.Max(0, cx - searchRadiusCells);
                int maxX = Mathf.Min(_cols - 1, cx + searchRadiusCells);
                int minY = Mathf.Max(0, cy - searchRadiusCells);
                int maxY = Mathf.Min(_rows - 1, cy + searchRadiusCells);

                for (int ny = minY; ny <= maxY; ny++)
                {
                    int rowOffset = ny * _cols;
                    for (int nx = minX; nx <= maxX; nx++)
                    {
                        int neighborCell = rowOffset + nx;
                        int start = _cellOffsets[neighborCell];
                        int end = _cellOffsets[neighborCell + 1];

                        for (int k = start; k < end; k++)
                        {
                            int j = _sortedParticleIndices[k];
                            if (i < j)
                            {
                                if (pairWriteCursor >= _neighborIndices.Length)
                                {
                                    Array.Resize(ref _neighborIndices, Mathf.Max(1024, _neighborIndices.Length * 2));
                                }
                                _neighborIndices[pairWriteCursor++] = j;
                            }
                        }
                    }
                }
            }

            _neighborOffsets[count] = pairWriteCursor;
            _totalCandidatePairs = pairWriteCursor;
        }

        public int GetCellIndex(Vector2 position)
        {
            GetCellCoords(position, out int cx, out int cy);
            return cy * _cols + cx;
        }

        public void GetCellCoords(Vector2 position, out int cx, out int cy)
        {
            float relX = position.x - _boundsMin.x;
            float relY = position.y - _boundsMin.y;

            cx = Mathf.Clamp(Mathf.FloorToInt(relX / _cellSize), 0, _cols - 1);
            cy = Mathf.Clamp(Mathf.FloorToInt(relY / _cellSize), 0, _rows - 1);
        }

        private void EnsureParticleCapacity(int count)
        {
            if (_sortedParticleIndices.Length < count)
            {
                int newSize = Mathf.NextPowerOfTwo(Mathf.Max(256, count));
                _sortedParticleIndices = new int[newSize];
                _particleCellIndices = new int[newSize];
            }

            if (_neighborOffsets.Length < count + 1)
            {
                int newSize = Mathf.NextPowerOfTwo(Mathf.Max(256, count + 1));
                _neighborOffsets = new int[newSize];
            }

            if (_neighborIndices.Length < count * 8)
            {
                _neighborIndices = new int[Mathf.Max(1024, count * 16)];
            }
        }
    }
}
