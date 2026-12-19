using System;
using System.IO;
using System.Security.Cryptography;
using UnityEngine;
using UnityEngine.Rendering;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // PROJECT RULE: pre-compressed BC7 / BC3 tiles are optional. Cache keys are hashes
        // of the exact PNG bytes so an art update cannot serve an old texture.
        const int TileEdge = 2048, TileHeader = 44;
        static string atlasTileFolder;
        static long tileOriginal, tileEncoded;
        static int tileCompleted, tileCopies, tileMisses, tileFailures, tileForced;
        static float tileMaxMs;

        static bool bc7;
        static int bc7Direct, bc7Hd, bc7Job, bc7Unaligned;
        static readonly System.Collections.Generic.Dictionary<string,string> bc7Index =
            new System.Collections.Generic.Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        static readonly System.Collections.Generic.Dictionary<string,Texture2D> namedBC7 =
            new System.Collections.Generic.Dictionary<string,Texture2D>(StringComparer.OrdinalIgnoreCase);
        static readonly System.Collections.Generic.Dictionary<Texture2D,Vector2Int> bc7MapSizes =
            new System.Collections.Generic.Dictionary<Texture2D,Vector2Int>();

        static void InitAtlasTiles()
        {
            var args = Environment.GetCommandLineArgs();
            bool enabled = atlasPoolOn && Array.IndexOf(args, "--no-atlas-tiles") < 0
                && (SystemInfo.copyTextureSupport & CopyTextureSupport.Basic) != 0;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            nativeAtlasHash = enabled && Array.IndexOf(args, "--managed-atlas-hash") < 0 && VerifyWindowsAtlasSha();
#endif
            if (FrameCosts) Debug.Log("[ATLAS_HASH] native=" + nativeAtlasHash);
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string folder = Path.Combine(root, "AtlasBC7");
            if (enabled && Array.IndexOf(args, "--atlas-dxt5") < 0 && SystemInfo.SupportsTextureFormat(TextureFormat.BC7))
            {
                try
                {
                    // Optional local cache drive. Packaged builds prefer the adjacent folder.
                    string config = Path.Combine(root, "AtlasBC7.path");
                    // Local launcher's two verified slots are replaced on patch.
                    // Keep the optional machine-local cache pointer outside them.
                    var game = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "ProjectDawn", "LauncherLocal", "Game");
                    if (!File.Exists(config) && (string.Equals(root, Path.Combine(game, "client-0"), StringComparison.OrdinalIgnoreCase)
                        || string.Equals(root, Path.Combine(game, "client-1"), StringComparison.OrdinalIgnoreCase)))
                        config = Path.Combine(game, "AtlasBC7.path");
                    if (!Directory.Exists(folder) && File.Exists(config))
                    {
                        string candidate = File.ReadAllText(config).Trim();
                        if (candidate.Length > 3 && char.IsLetter(candidate[0]) && candidate[1] == ':'
                            && (candidate[2] == '/' || candidate[2] == '\\')) folder = Path.GetFullPath(candidate);
                    }
                    var index = Path.Combine(folder, "index.tsv");
                    if (File.Exists(index))
                    {
                        foreach (string row in File.ReadLines(index))
                        {
                            if (row.IndexOf(".png\t", StringComparison.OrdinalIgnoreCase) < 0
                                && !row.StartsWith("R/Ergon/hd/", StringComparison.Ordinal)) continue;
                            string[] cols = row.Split('\t');
                            if (cols.Length != 6 || cols[2].Length != 64 || !IsDigest(cols[2])) continue;
                            bc7Index[cols[0]] = cols[2];
                        }
                        bc7 = bc7Index.Count != 0;
                    }
                }
                catch (Exception ex)
                {
                    bc7Index.Clear();
                    Debug.LogWarning("[ATLAS_TILES] BC7 index " + ex.Message);
                }
            }
            string path = bc7 ? folder : Path.Combine(root, "AtlasTiles");
            // The launcher only installs files below the player data folder. Those tiles are deflated (.dtz, Tools/PackAtlasTiles.py).
            if (!bc7 && !Directory.Exists(path)) path = Path.Combine(Application.streamingAssetsPath, "AtlasTiles");
            atlasTileFolder = enabled && (bc7 || SystemInfo.SupportsTextureFormat(TextureFormat.DXT5))
                && Directory.Exists(path) ? path : null;
            Debug.Log("[ATLAS_TILES] enabled=" + (atlasTileFolder != null) + " format=" +
                (bc7 ? "BC7" : atlasTileFolder == null ? "PNG" : "DXT5") + " edge=" + TileEdge + " folder=" + path);
        }

        static bool IsDigest(string s)
        {
            foreach (char c in s)
                if (!(c >= '0' && c <= '9' || c >= 'a' && c <= 'f')) return false;
            return true;
        }

        static byte[] IndexedBC7(string key)
        {
            if (!bc7 || !bc7Index.TryGetValue(key, out string digest)) return null;
            try
            {
                return ReadBlockFile(digest, 0, 0);
            }
            catch (Exception)
            {
                System.Threading.Interlocked.Increment(ref tileFailures);
                return null;
            }
        }

        // PROJECT RULE: keep both content-address and payload verification. On Windows,
        // avoid two large managed SHA passes on a cold atlas draw. No shared hash state.
        static volatile bool nativeAtlasHash;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        [System.Runtime.InteropServices.DllImport("bcrypt.dll", ExactSpelling = true)]
        static extern int BCryptHash(IntPtr algorithm, IntPtr secret, uint secretSize, IntPtr data, uint length,
            [System.Runtime.InteropServices.Out] byte[] result, uint resultSize);

        static byte[] WindowsAtlasSha(byte[] bytes, int offset, int count)
        {
            var hash = new byte[32];
            var pin = System.Runtime.InteropServices.GCHandle.Alloc(bytes, System.Runtime.InteropServices.GCHandleType.Pinned);
            try
            {
                // BCRYPT_SHA256_ALG_HANDLE (bcrypt.h), Windows 10+.
                int status = BCryptHash(new IntPtr(0x41), IntPtr.Zero, 0, IntPtr.Add(pin.AddrOfPinnedObject(), offset),
                    (uint)count, hash, (uint)hash.Length);
                return status == 0 ? hash : null;
            }
            finally { pin.Free(); }
        }

        static bool VerifyWindowsAtlasSha()
        {
            try
            {
                var test = new byte[] { 0, 97, 98, 99, 0 };
                var hash = WindowsAtlasSha(test, 1, 3);
                if (hash == null) return false;
                using (var sha = SHA256.Create())
                {
                    var reference = sha.ComputeHash(test, 1, 3);
                    for (int i = 0; i < reference.Length; ++i)
                        if (reference[i] != hash[i]) return false;
                }
                return true;
            }
            catch (DllNotFoundException) { return false; }
            catch (EntryPointNotFoundException) { return false; }
        }
#endif

        static byte[] AtlasSha(byte[] bytes, int offset, int count)
        {
            if (offset < 0 || count < 0 || offset > bytes.Length - count) throw new InvalidDataException();
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            if (nativeAtlasHash)
            {
                var result = WindowsAtlasSha(bytes, offset, count);
                if (result != null) return result;
                nativeAtlasHash = false;
            }
#endif
            using (var sha = SHA256.Create()) return sha.ComputeHash(bytes, offset, count);
        }

        static byte[] ReadBlockFile(string digest, int expectedW, int expectedH)
        {
            string path = Path.Combine(atlasTileFolder, digest + (bc7 ? ".bt1" : ".dt1"));
            var info = new FileInfo(path);
            if (!info.Exists && !bc7) return ReadPackedTile(Path.ChangeExtension(path, ".dtz"), expectedW, expectedH);
            if (!info.Exists)
            {
                System.Threading.Interlocked.Increment(ref tileMisses);
                return null;
            }
            if (info.Length < TileHeader || info.Length > TileHeader + 16384L * 16384) throw new InvalidDataException();
            return CheckBlocks(File.ReadAllBytes(path), expectedW, expectedH);
        }

        // .dtz: the same 44-byte header, then the payload as one raw deflate stream.
        static byte[] ReadPackedTile(string path, int expectedW, int expectedH)
        {
            if (!File.Exists(path))
            {
                System.Threading.Interlocked.Increment(ref tileMisses);
                return null;
            }
            byte[] packed = File.ReadAllBytes(path);
            if (packed.Length < TileHeader) throw new InvalidDataException();
            int w = BitConverter.ToInt32(packed, 4), h = BitConverter.ToInt32(packed, 8);
            if (w <= 0 || h <= 0 || w > 16384 || h > 16384) throw new InvalidDataException();
            var bytes = new byte[TileHeader + ((w + 3) & ~3) * ((h + 3) & ~3)];
            Buffer.BlockCopy(packed, 0, bytes, 0, TileHeader);
            using (var stream = new System.IO.Compression.DeflateStream(
                new MemoryStream(packed, TileHeader, packed.Length - TileHeader), System.IO.Compression.CompressionMode.Decompress))
            {
                int at = TileHeader;
                while (at < bytes.Length)
                {
                    int n = stream.Read(bytes, at, bytes.Length - at);
                    if (n <= 0) throw new InvalidDataException();
                    at += n;
                }
                if (stream.ReadByte() >= 0) throw new InvalidDataException();
            }
            return CheckBlocks(bytes, expectedW, expectedH);
        }

        static byte[] CheckBlocks(byte[] bytes, int expectedW, int expectedH)
        {
            int w = BitConverter.ToInt32(bytes, 4), h = BitConverter.ToInt32(bytes, 8);
            int pw = (w + 3) & ~3, ph = (h + 3) & ~3;
            if (w <= 0 || h <= 0 || w > 16384 || h > 16384 || bytes.Length != TileHeader + pw * ph
                || BitConverter.ToInt32(bytes, 0) != (bc7 ? 0x31305442 : 0x31305444)
                || expectedW != 0 && (w != expectedW || h != expectedH)) throw new InvalidDataException();
            var check = AtlasSha(bytes, TileHeader, pw * ph);
            for (int i = 0; i < check.Length; ++i)
                if (check[i] != bytes[12+i]) throw new InvalidDataException();
            return bytes;
        }

        // Match the frame table to BC7's padded footprint. Direct images with no
        // UV-aware consumer must retain their exact dimensions.
        static Texture2D UploadBC7(byte[] blocks, bool acceptsPadding)
        {
            if (blocks == null) return null;
            int w = BitConverter.ToInt32(blocks, 4), h = BitConverter.ToInt32(blocks, 8);
            if (!acceptsPadding && (w % 4 != 0 || h % 4 != 0))
            {
                bc7Unaligned++;
                return null;
            }
            var job = new AtlasJob { Width=(w+3)&~3, Height=(h+3)&~3,
                Bytes=4L*w*h, Pixels=blocks, TileOffset=TileHeader };
            if (job.Width > SystemInfo.maxTextureSize || job.Height > SystemInfo.maxTextureSize) return null;
            try
            {
                while (job.TileY < job.Height) CopyAtlasTile(job);
                return TakeAtlasTiles(job);
            }
            catch (Exception)
            {
                DiscardTiles(job);
                tileFailures++;
                return null;
            }
        }

        // Only non-readable static PNG consumers opt in. Editor previews, CPU pixel
        // edits and unaligned fixed-size UI icons keep the original loader.
        internal static bool LoadContentPng(ref Texture2D target, byte[] png, bool sheet = false)
        {
            // DXT5 tiles exist only for large Ergon sheets. The PNG hash decides, so a sheet drawn before its preload also uses them.
            if (atlasTileFolder != null && png != null && (bc7 || sheet))
            {
                var src = new AtlasJob { Png = png, Resource = bc7 ? "" : "Ergon/full/", Bytes = AtlasPixelBytes(png) };
                Texture2D loaded = UploadBC7(TryReadTiles(src), sheet);
                if (loaded != null)
                {
                    if (target != null)
                    {
                        loaded.filterMode = target.filterMode;
                        loaded.wrapMode = target.wrapMode;
                        Destroy(target);
                    }
                    target = loaded;
                    bc7Direct++;
                    return true;
                }
            }
            return target.LoadImage(png, true);
        }

        internal static Texture2D LoadContentTexture(string key, bool map = false)
        {
            if (!bc7 || string.IsNullOrEmpty(key)) return Resources.Load<Texture2D>(key);
            string name = map ? "map:" + key : key;
            if (namedBC7.TryGetValue(name, out var cached) && cached != null) return cached;
            byte[] bytes = IndexedBC7("R/" + key + ".png");
            Texture2D tex = UploadBC7(bytes, map);
            if (tex == null) return namedBC7[name] = Resources.Load<Texture2D>(key);
            tex.name = Path.GetFileName(key);
            if (map) bc7MapSizes[tex] = new Vector2Int(BitConverter.ToInt32(bytes,4),BitConverter.ToInt32(bytes,8));
            bc7Direct++;
            return namedBC7[name] = tex;
        }

        public static Vector2Int ContentSize(Texture2D texture) =>
            bc7 && bc7MapSizes.TryGetValue(texture, out var size) ? size : new Vector2Int(texture.width,texture.height);

        static void ReportAtlasTiles()
        {
            Debug.Log(FormattableString.Invariant($"[ATLAS_TILES] complete={tileCompleted} copies={tileCopies} originalMiB={tileOriginal >> 20} encodedMiB={tileEncoded >> 20} forced={tileForced} missed={tileMisses} failed={tileFailures} maxPartMs={tileMaxMs:F2} direct={bc7Direct} hd={bc7Hd} imported={bc7Job} unaligned={bc7Unaligned}"));
        }

        // Worker only. Neither a missing page nor a corrupt one may prevent PNG fallback.
        static byte[] TryReadTiles(AtlasJob job)
        {
            if (atlasTileFolder == null || job.Red || job.Png == null || job.Png.Length < 24
                || (!bc7 && (job.Bytes < (8L << 20) || !job.Resource.StartsWith("Ergon/full/", StringComparison.Ordinal)))) return null;
            try
            {
                string key = BitConverter.ToString(AtlasSha(job.Png, 0, job.Png.Length)).Replace("-", "").ToLowerInvariant();
                var p = job.Png;
                int w = p[16] << 24 | p[17] << 16 | p[18] << 8 | p[19];
                int h = p[20] << 24 | p[21] << 16 | p[22] << 8 | p[23];
                var bytes = ReadBlockFile(key, w, h);
                if (bytes == null) return null;
                job.Width = (w + 3) & ~3;
                job.Height = (h + 3) & ~3;
                job.TileOffset = TileHeader;
                return bytes;
            }
            catch (Exception)
            {
                System.Threading.Interlocked.Increment(ref tileFailures);
                return null;
            }
        }

        static Texture2D NewTileTexture(int w, int h) =>
            new Texture2D(w, h, bc7 ? TextureFormat.BC7 : TextureFormat.DXT5, 1, false, true)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

        // Main thread. The destination remains private until every block is copied.
        // Do not Apply it again after a GPU copy, which would overwrite the tiles.
        static void CopyAtlasTile(AtlasJob job)
        {
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
            int x = job.TileX, y = job.TileY;
            int w = Math.Min(TileEdge, job.Width - x), h = Math.Min(TileEdge, job.Height - y);
            bool single = w == job.Width && h == job.Height;
            Texture2D part = null;
            try
            {
                if (!single && job.TileTarget == null)
                {
                    job.TileTarget = NewTileTexture(job.Width, job.Height);
                    job.TileTarget.Apply(false, true);
                }
                part = NewTileTexture(w, h);
                var raw = part.GetRawTextureData<byte>();
                if (raw.Length != w * h) throw new InvalidDataException("Invalid compressed tile footprint");
                Unity.Collections.NativeArray<byte>.Copy(job.Pixels, job.TileOffset, raw, 0, raw.Length);
                part.Apply(false, true);
                if (single)
                {
                    job.TileTarget = part;
                    part = null;
                }
                else Graphics.CopyTexture(part, 0, 0, 0, 0, w, h, job.TileTarget, 0, 0, x, y);

                job.TileOffset += w * h;
                job.TileX += w;
                if (job.TileX == job.Width)
                {
                    job.TileX = 0;
                    job.TileY += h;
                }
                tileCopies++;
            }
            finally
            {
                if (part != null) Destroy(part);
                float ms = (float)((System.Diagnostics.Stopwatch.GetTimestamp() - start) * 1000.0 / System.Diagnostics.Stopwatch.Frequency);
                tileMaxMs = Mathf.Max(tileMaxMs, ms);
                probeUploadMs += ms;
                atlasUploadMs += ms;
            }
        }

        static void DiscardTiles(AtlasJob job)
        {
            if (job.TileTarget != null) Destroy(job.TileTarget);
            job.TileTarget = null;
        }

        static bool PumpAtlasTile(AtlasJob job)
        {
            if (job.TileOffset == 0) return true;
            try
            {
                CopyAtlasTile(job);
                return job.TileY == job.Height;
            }
            catch (Exception ex)
            {
                DiscardTiles(job);
                tileFailures++;
                Debug.LogWarning("[ATLAS_TILES] fallback " + job.Resource + " " + ex.Message);
                job.Pixels = null;
                job.State = 3;
                return true;
            }
        }

        static Texture2D TakeAtlasTiles(AtlasJob job)
        {
            // A real draw may arrive while a texture is only partially transferred.
            // Complete it here rather than publish missing regions.
            if (job.TileY < job.Height) tileForced++;
            try
            {
                while (job.TileY < job.Height) CopyAtlasTile(job);
                Texture2D ready = job.TileTarget;
                job.TileTarget = null;
                tileCompleted++;
                tileOriginal += job.Bytes;
                tileEncoded += job.Pixels.Length - TileHeader;
                job.Pixels = null;
                atlasDecodeThreadMs += job.DecodeMs;
                atlasUploads++;
                return ready;
            }
            catch
            {
                DiscardTiles(job);
                tileFailures++;
                throw;
            }
        }
    }
}
