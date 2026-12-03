using System;

namespace Sandwright.Sim
{
    public struct DigResult
    {
        public float Kg;
        public float Depth01;
        public int DirtyChunks;
    }

    public sealed class SandField
    {
        public const float RemovableKg = 10000f;
        public const int ChunkSize = 16;

        public int Resolution { get; private set; }
        public float WorldSize { get; private set; }
        public float CellSize { get; private set; }
        public int ChunkCount { get; private set; }
        public float Density { get; private set; }

        readonly float[] _height;
        readonly float[] _bedrock;
        readonly float[] _initial;
        readonly bool[] _dirty;
        readonly bool[] _sweep;

        public SandField(int resolution, float worldSize)
        {
            if (resolution < ChunkSize || resolution % ChunkSize != 0)
                throw new ArgumentException("resolution must be a multiple of 16");
            Resolution = resolution;
            WorldSize = worldSize;
            CellSize = worldSize / resolution;
            ChunkCount = resolution / ChunkSize;
            int n = resolution * resolution;
            _height = new float[n];
            _bedrock = new float[n];
            _initial = new float[n];
            _dirty = new bool[ChunkCount * ChunkCount];
            _sweep = new bool[ChunkCount * ChunkCount];
            Generate();
        }

        public int CellCount { get { return _height.Length; } }
        public float HeightAt(int i) { return _height[i]; }
        public float BedrockAt(int i) { return _bedrock[i]; }
        public float InitialAt(int i) { return _initial[i]; }

        public float RemainingKg
        {
            get
            {
                double sum = 0;
                for (int i = 0; i < _height.Length; i++)
                    sum += _height[i] - _bedrock[i];
                return (float)(sum * CellSize * CellSize * Density);
            }
        }

        public float RemovedKg { get { return RemovableKg - RemainingKg; } }

        public float Progress
        {
            get
            {
                float p = RemovedKg / RemovableKg;
                if (p < 0f) return 0f;
                if (p > 1f) return 1f;
                return p;
            }
        }

        void Generate()
        {
            int res = Resolution;
            for (int z = 0; z < res; z++)
            {
                for (int x = 0; x < res; x++)
                {
                    float nx = x / (float)(res - 1);
                    float nz = z / (float)(res - 1);
                    float dune = 1.1f + 2.2f * (0.5f + 0.5f * (float)Math.Sin(nx * 6.2) * (float)Math.Cos(nz * 5.1));
                    dune += 1.4f * nx * nz;
                    int i = z * res + x;
                    _bedrock[i] = 0.15f;
                    _height[i] = 0.15f + dune;
                    _initial[i] = _height[i];
                }
            }
            double volume = 0;
            for (int i = 0; i < _height.Length; i++)
                volume += _height[i] - _bedrock[i];
            volume *= CellSize * CellSize;
            Density = (float)(RemovableKg / volume);
        }

        public void Refill()
        {
            Array.Copy(_initial, _height, _height.Length);
            Array.Clear(_dirty, 0, _dirty.Length);
        }

        public bool TryCell(float worldX, float worldZ, out int x, out int z)
        {
            x = (int)(worldX / CellSize);
            z = (int)(worldZ / CellSize);
            if (x < 0 || z < 0 || x >= Resolution || z >= Resolution)
            {
                x = 0;
                z = 0;
                return false;
            }
            return true;
        }

        public float Sample(float worldX, float worldZ)
        {
            int x, z;
            if (!TryCell(worldX, worldZ, out x, out z))
                return _bedrock[0];
            return _height[z * Resolution + x];
        }

        public float Depth01(float worldX, float worldZ, float radius)
        {
            if (radius < CellSize * 0.25f) radius = CellSize * 0.25f;
            int x0, x1, z0, z1;
            Bounds(worldX, worldZ, radius, out x0, out x1, out z0, out z1);
            double sum = 0;
            int count = 0;
            float r2 = radius * radius;
            for (int z = z0; z <= z1; z++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    if (!Inside(x, z, worldX, worldZ, r2)) continue;
                    int i = z * Resolution + x;
                    float column = _initial[i] - _bedrock[i];
                    if (column <= 0.0001f) continue;
                    sum += (_initial[i] - _height[i]) / column;
                    count++;
                }
            }
            if (count == 0) return 0f;
            return (float)(sum / count);
        }

        public DigResult Dig(float worldX, float worldZ, float radius, float kgPerSec, float dt, float maxKg)
        {
            var result = new DigResult();
            if (dt <= 0f || kgPerSec <= 0f || maxKg <= 0f) return result;
            if (radius < CellSize * 0.25f) radius = CellSize * 0.25f;
            float budget = kgPerSec * dt;
            if (budget > maxKg) budget = maxKg;
            int x0, x1, z0, z1;
            Bounds(worldX, worldZ, radius, out x0, out x1, out z0, out z1);
            float area = CellSize * CellSize;
            float r2 = radius * radius;
            float taken = 0f;
            double depthSum = 0;
            int depthCount = 0;

            for (int pass = 0; pass < 4 && budget - taken > 0.00001f; pass++)
            {
                double weightSum = 0;
                for (int z = z0; z <= z1; z++)
                {
                    for (int x = x0; x <= x1; x++)
                    {
                        float w = Weight(x, z, worldX, worldZ, radius, r2);
                        if (w <= 0f) continue;
                        int i = z * Resolution + x;
                        float avail = (_height[i] - _bedrock[i]) * area * Density;
                        if (avail > 0.00001f) weightSum += w;
                    }
                }
                if (weightSum <= 0) break;
                float room = budget - taken;
                for (int z = z0; z <= z1; z++)
                {
                    for (int x = x0; x <= x1; x++)
                    {
                        float w = Weight(x, z, worldX, worldZ, radius, r2);
                        if (w <= 0f) continue;
                        int i = z * Resolution + x;
                        float avail = (_height[i] - _bedrock[i]) * area * Density;
                        if (avail <= 0.00001f) continue;
                        float share = (float)(w / weightSum) * room;
                        if (share > avail) share = avail;
                        _height[i] -= share / (area * Density);
                        if (_height[i] < _bedrock[i]) _height[i] = _bedrock[i];
                        taken += share;
                        MarkCell(x, z);
                        float column = _initial[i] - _bedrock[i];
                        if (column > 0.0001f)
                        {
                            depthSum += (_initial[i] - _height[i]) / column;
                            depthCount++;
                        }
                    }
                }
            }

            result.Kg = taken;
            result.Depth01 = depthCount == 0 ? 0f : (float)(depthSum / depthCount);
            result.DirtyChunks = DirtyCount();
            return result;
        }

        public void Slump(int maxCells)
        {
            Array.Clear(_sweep, 0, _sweep.Length);
            for (int i = 0; i < _dirty.Length; i++)
            {
                if (!_dirty[i]) continue;
                int cx = i % ChunkCount;
                int cz = i / ChunkCount;
                for (int dz = -1; dz <= 1; dz++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int nx = cx + dx;
                        int nz = cz + dz;
                        if (nx < 0 || nz < 0 || nx >= ChunkCount || nz >= ChunkCount) continue;
                        _sweep[nz * ChunkCount + nx] = true;
                    }
                }
            }

            float talus = CellSize * 0.85f;
            int visits = 0;
            for (int sweep = 0; sweep < 2; sweep++)
            {
                for (int cz = 0; cz < ChunkCount; cz++)
                {
                    for (int cx = 0; cx < ChunkCount; cx++)
                    {
                        if (!_sweep[cz * ChunkCount + cx]) continue;
                        int xStart = cx * ChunkSize;
                        int zStart = cz * ChunkSize;
                        for (int z = zStart; z < zStart + ChunkSize; z++)
                        {
                            for (int x = xStart; x < xStart + ChunkSize; x++)
                            {
                                if (visits++ >= maxCells) return;
                                Relax(x, z, x + 1, z, talus);
                                Relax(x, z, x, z + 1, talus);
                            }
                        }
                    }
                }
            }
        }

        public int CopyDirty(int[] buffer)
        {
            int w = 0;
            for (int i = 0; i < _dirty.Length && w < buffer.Length; i++)
            {
                if (_dirty[i]) buffer[w++] = i;
            }
            return w;
        }

        public void ClearDirty()
        {
            Array.Clear(_dirty, 0, _dirty.Length);
        }

        public void ClearChunk(int index)
        {
            if (index >= 0 && index < _dirty.Length) _dirty[index] = false;
        }

        public bool IsChunkDirty(int index) { return _dirty[index]; }

        public void CopyHeights(float[] dest)
        {
            if (dest.Length != _height.Length) throw new ArgumentException("height length");
            Array.Copy(_height, dest, _height.Length);
        }

        public void LoadHeights(float[] src)
        {
            if (src == null || src.Length != _height.Length) throw new ArgumentException("height length");
            for (int i = 0; i < src.Length; i++)
            {
                float h = src[i];
                if (h < _bedrock[i]) h = _bedrock[i];
                _height[i] = h;
            }
        }

        void Relax(int x, int z, int x2, int z2, float talus)
        {
            if (x2 >= Resolution || z2 >= Resolution || x >= Resolution || z >= Resolution) return;
            int a = z * Resolution + x;
            int b = z2 * Resolution + x2;
            if (_height[a] < _height[b])
            {
                int t = a;
                a = b;
                b = t;
                int tx = x;
                x = x2;
                x2 = tx;
                int tz = z;
                z = z2;
                z2 = tz;
            }
            float diff = _height[a] - _height[b];
            if (diff <= talus) return;
            float move = (diff - talus) * 0.5f;
            float avail = _height[a] - _bedrock[a];
            if (move > avail) move = avail;
            if (move <= 0f) return;
            _height[a] -= move;
            _height[b] += move;
            MarkCell(x, z);
            MarkCell(x2, z2);
        }

        void MarkCell(int x, int z)
        {
            int cx = x / ChunkSize;
            int cz = z / ChunkSize;
            if (cx < 0 || cz < 0 || cx >= ChunkCount || cz >= ChunkCount) return;
            _dirty[cz * ChunkCount + cx] = true;
        }

        int DirtyCount()
        {
            int n = 0;
            for (int i = 0; i < _dirty.Length; i++)
                if (_dirty[i]) n++;
            return n;
        }

        void Bounds(float worldX, float worldZ, float radius, out int x0, out int x1, out int z0, out int z1)
        {
            x0 = (int)Math.Floor((worldX - radius) / CellSize);
            x1 = (int)Math.Floor((worldX + radius) / CellSize);
            z0 = (int)Math.Floor((worldZ - radius) / CellSize);
            z1 = (int)Math.Floor((worldZ + radius) / CellSize);
            if (x0 < 0) x0 = 0;
            if (z0 < 0) z0 = 0;
            if (x1 >= Resolution) x1 = Resolution - 1;
            if (z1 >= Resolution) z1 = Resolution - 1;
        }

        bool Overlaps(int x, int z, float worldX, float worldZ, float radius, out float centerDistance)
        {
            float x0 = x * CellSize;
            float z0 = z * CellSize;
            float closestX = worldX < x0 ? x0 : (worldX > x0 + CellSize ? x0 + CellSize : worldX);
            float closestZ = worldZ < z0 ? z0 : (worldZ > z0 + CellSize ? z0 + CellSize : worldZ);
            float dx = closestX - worldX;
            float dz = closestZ - worldZ;
            float cx = (x + 0.5f) * CellSize - worldX;
            float cz = (z + 0.5f) * CellSize - worldZ;
            centerDistance = (float)Math.Sqrt(cx * cx + cz * cz);
            return dx * dx + dz * dz <= radius * radius;
        }

        bool Inside(int x, int z, float worldX, float worldZ, float r2)
        {
            float ignored;
            return Overlaps(x, z, worldX, worldZ, (float)Math.Sqrt(r2), out ignored);
        }

        float Weight(int x, int z, float worldX, float worldZ, float radius, float r2)
        {
            float centerDistance;
            if (!Overlaps(x, z, worldX, worldZ, radius, out centerDistance)) return 0f;
            float w = 1f - centerDistance / (radius + CellSize);
            if (w < 0.2f) w = 0.2f;
            return w * w;
        }
    }

    public sealed class SandMeshBuffer
    {
        public float[] Px;
        public float[] Py;
        public float[] Pz;
        public int[] Triangles;
        public byte[] Colors;
        public int VertexCount;
        public int IndexCount;

        public void BuildChunk(SandField field, int chunkX, int chunkZ)
        {
            int n = SandField.ChunkSize;
            int quads = n * n;
            int verts = quads * 4;
            int indices = quads * 6;
            Ensure(verts, indices);
            VertexCount = verts;
            IndexCount = indices;
            int v = 0;
            int t = 0;
            int x0 = chunkX * n;
            int z0 = chunkZ * n;
            float cs = field.CellSize;
            for (int z = 0; z < n; z++)
            {
                for (int x = 0; x < n; x++)
                {
                    int cx = x0 + x;
                    int cz = z0 + z;
                    int i = cz * field.Resolution + cx;
                    float h = field.HeightAt(i);
                    float bed = field.BedrockAt(i);
                    float ini = field.InitialAt(i);
                    float column = ini - bed;
                    float shade = column > 0.0001f ? (h - bed) / column : 0f;
                    if (shade < 0f) shade = 0f;
                    if (shade > 1f) shade = 1f;
                    byte r = (byte)(92 + shade * 148);
                    byte g = (byte)(52 + shade * 108);
                    byte b = (byte)(28 + shade * 48);
                    if (h - bed < 0.05f)
                    {
                        r = 78;
                        g = 80;
                        b = 84;
                    }
                    float xL = cx * cs;
                    float zL = cz * cs;
                    Write(v++, xL, h, zL, r, g, b);
                    Write(v++, xL + cs, h, zL, r, g, b);
                    Write(v++, xL + cs, h, zL + cs, r, g, b);
                    Write(v++, xL, h, zL + cs, r, g, b);
                    int b0 = v - 4;
                    Triangles[t++] = b0;
                    Triangles[t++] = b0 + 2;
                    Triangles[t++] = b0 + 1;
                    Triangles[t++] = b0;
                    Triangles[t++] = b0 + 3;
                    Triangles[t++] = b0 + 2;
                }
            }
        }

        void Write(int i, float x, float y, float z, byte r, byte g, byte b)
        {
            Px[i] = x;
            Py[i] = y;
            Pz[i] = z;
            int c = i * 4;
            Colors[c] = r;
            Colors[c + 1] = g;
            Colors[c + 2] = b;
            Colors[c + 3] = 255;
        }

        void Ensure(int verts, int indices)
        {
            if (Px != null && Px.Length >= verts && Triangles != null && Triangles.Length >= indices) return;
            Px = new float[verts];
            Py = new float[verts];
            Pz = new float[verts];
            Colors = new byte[verts * 4];
            Triangles = new int[indices];
        }
    }

    public static class FrameBudget
    {
        public const int MaxChunksPerFrame = 2;

        public static int ChunksThisFrame(int dirty)
        {
            if (dirty < 0) dirty = 0;
            return dirty > MaxChunksPerFrame ? MaxChunksPerFrame : dirty;
        }

        public static int GridForMemory(int megabytes)
        {
            return megabytes < 3500 ? 96 : 128;
        }

        public static bool SsaoForMemory(int megabytes)
        {
            return megabytes >= 3500;
        }

        public static int EstimateDrawCalls(int chunks, int props, bool particles)
        {
            return chunks + props + (particles ? 1 : 0) + 2;
        }
    }

    public static class ReplayCurve
    {
        public static float Multiplier(int round)
        {
            if (round <= 1) return 1f;
            if (round == 2) return 1.5f;
            if (round == 3) return 2f;
            if (round == 4) return 2.5f;
            return 3f;
        }
    }
}
