using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace R6VegasKoreanPatcher
{
    // 시작 캐시: size·sha256·target_*와 delta는 압축을 푼 내용 기준이다. 디스크에 있는 파일은 packed_*로 확인한다.
    public sealed class PatchCache : PatchFile { public long packed_size; public string packed_sha256; public int header_size; }
    public sealed class AddedAsset { public string path, sha256; public long size; }
    public sealed class PatchManifest
    {
        public int schema, file_count;
        public string version, title_id, xex_sha256;
        public long xex_size;
        public PatchFile[] files;
        public PatchCache cache;
        // 자막 코드가 든 default.xex. Bloom.Levels 순서로 블룸 세기마다 8개씩이고, 그 안의 순서는 치트 비트 값 0~7(0은 치트 없음)이다. 원본을 xextool로 풀어 둔 파일이 기준이다.
        public PatchFile[] xex;
        // 게임에 원래 없는 자막 자료. 차분이 아니라 통째로 넣는다.
        public AddedAsset[] added;
    }

    // 레인보우 식스 베가스 (Xbox 360) 디스크 1장을 패치한다.
    // 원본의 모든 파일을 작업 폴더로 꺼내고, 바뀐 파일만 xdelta로 바꾼 뒤(원본·결과 해시 확인) ISO/GOD/XEX로 만든다.
    public sealed class XboxPatchEngine
    {
        private readonly MonotonicProgress progress;
        private readonly Action<string> message;
        internal const string TitleId = "555307D6";
        private const string GameName = "레인보우 식스 베가스";

        public XboxPatchEngine(Action<int> report, Action<string> message)
        { progress = new MonotonicProgress(report); this.message = message ?? delegate { }; }

        public sealed class Outputs { public bool Iso, God, Xex; public bool Any { get { return Iso || God || Xex; } } }

        internal static PatchManifest LoadManifest(string package)
        {
            var plan = Package.Load<PatchManifest>(package, BuildInfo.XboxManifestHash);
            Storage.Require(plan != null && plan.schema == 1 && plan.title_id == TitleId && plan.file_count > 0 && plan.xex_size > 0 && Package.IsHash(plan.xex_sha256), "패치 목록이 잘못되었습니다.");
            Package.ValidateFiles(plan.files.Concat(new PatchFile[] { plan.cache }).Concat(plan.xex ?? new PatchFile[0]).ToArray());
            Storage.Require(plan.xex != null && plan.xex.Length == 8 * Bloom.Levels.Length && plan.added != null && plan.added.Length > 0 && plan.added.All(f => f != null && f.size > 0 && Package.IsHash(f.sha256) && f.path == Path.GetFileName(f.path)) && plan.cache.packed_size > 0 && plan.cache.header_size > 0 && Package.IsHash(plan.cache.packed_sha256), "패치 목록이 잘못되었습니다.");
            return plan;
        }

        // 원본 1장: ISO·GOD는 디스크 이미지 안의 파일, XEX는 폴더 안의 파일을 읽는다.
        internal sealed class DiscInput : IDisposable
        {
            public XboxSource Source;
            public Stream Image;
            public Dictionary<string, Tuple<long, long>> Entries;
            public long Size(string path) { Tuple<long, long> e; return Entries.TryGetValue(path, out e) ? e.Item2 : -1; }
            public void CopyTo(string path, Stream target, Action<long> copied)
            {
                if (Image == null) using (var file = new FileStream(Package.SafePath(Source.Path, path), FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20)) Copy(file, 0, file.Length, target, copied);
                else Copy(Image, Entries[path].Item1, Entries[path].Item2, target, copied);
            }
            private static void Copy(Stream source, long offset, long length, Stream target, Action<long> copied)
            {
                byte[] buffer = new byte[1 << 20]; source.Position = offset; long done = 0;
                while (done < length)
                {
                    int read = source.Read(buffer, 0, (int)Math.Min(buffer.Length, length - done));
                    Storage.Require(read > 0, "원본 파일을 끝까지 읽지 못했습니다.");
                    target.Write(buffer, 0, read); done += read; if (copied != null) copied(read);
                }
            }
            public void Dispose() { if (Image != null) Image.Dispose(); Image = null; }
        }

        internal static DiscInput Open(XboxSource source)
        {
            var input = new DiscInput { Source = source };
            if (source.Kind == XboxSourceKind.Xex)
            {
                string root = Path.GetFullPath(source.Path).TrimEnd('\\') + "\\";
                input.Entries = new Dictionary<string, Tuple<long, long>>(StringComparer.OrdinalIgnoreCase);
                foreach (string file in Directory.GetFiles(source.Path, "*", SearchOption.AllDirectories))
                    input.Entries[file.Substring(root.Length).Replace('\\', '/')] = Tuple.Create(0L, new FileInfo(file).Length);
                return input;
            }
            input.Image = source.Kind == XboxSourceKind.Iso ? (Stream)new FileStream(source.Path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20) : new GodImageStream(source.GodDataDirectory);
            try { input.Entries = XdvdfsReader.ReadFiles(input.Image); }
            catch (InvalidDataException) { input.Dispose(); throw new InvalidDataException("Xbox 360 디스크 이미지가 아닙니다: " + source.DisplayName); }
            catch { input.Dispose(); throw; }
            return input;
        }

        // 파일 수와 바뀔 파일의 크기로 지원판인지 먼저 본다. 원본인지는 패치할 때 해시로 확정한다.
        internal static bool Match(DiscInput input, PatchManifest plan)
        { return GameFiles(input.Entries) == plan.file_count && input.Size("default.xex") == plan.xex_size && plan.files.All(f => input.Size(f.path) == f.size) && input.Size(plan.cache.path) == plan.cache.packed_size; }

        // $SystemUpdate(시스템 업데이트)는 XEX 폴더에 없을 수 있어 개수에서 뺀다.
        internal static int GameFiles(Dictionary<string, Tuple<long, long>> entries) { return entries.Keys.Count(k => !k.StartsWith("$")); }

        internal string[] Run(XboxSource source, string package, Outputs outputs, Cheats cheats, int bloom)
        {
            int level = Array.IndexOf(Bloom.Levels, bloom);
            Storage.Require(level >= 0, "Xbox 360판의 블룸 세기는 " + string.Join(", ", Bloom.Levels) + " 중 하나여야 합니다.");
            Storage.Require(outputs != null && outputs.Any, "출력 형식을 하나 이상 선택해 주세요.");
            Storage.Require(source != null && source.Exists(), "원본 게임을 선택해 주세요.");
            var plan = LoadManifest(package);
            progress.Set(100);
            var xex = plan.xex[level * 8 + cheats.Mask];
            Package.RequireDeltas(package, plan.files.Concat(new PatchFile[] { plan.cache, xex }));
            foreach (var f in plan.added)
            {
                string path = Package.SafePath(package, f.path);
                Storage.Require(File.Exists(path) && Storage.HashFile(path) == f.sha256, "패치 자료가 없거나 손상되었습니다: " + f.path);
            }
            ToolRunner.RequireTools("xdelta3.exe", outputs.Iso || outputs.God ? "exiso.exe" : null, outputs.God ? "iso2god.exe" : null, "xextool.exe");
            progress.Set(300);

            message("원본 확인 중: [" + source.KindLabel + "] " + source.DisplayName);
            using (var input = Open(source))
            {
                Storage.Require(Match(input, plan), "지원하는 " + GameName + " 원본이 아닙니다: " + source.DisplayName + "\n변경되지 않은 원본을 사용해 주세요.");
                return Patch(input, plan, package, outputs, xex, bloom);
            }
        }

        private string[] Patch(DiscInput input, PatchManifest plan, string package, Outputs outputs, PatchFile xex, int bloom)
        {
            var source = input.Source;
            string parent = source.OutputDirectory;
            var drive = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(parent)));
            long total = input.Entries.Values.Sum(e => e.Item2);
            long required = total + (outputs.Iso || outputs.God ? total : 0) + (outputs.God ? total : 0) + 1024L * 1024 * 1024;
            if (outputs.Iso || outputs.God) Storage.Require(!string.Equals(drive.DriveFormat, "FAT32", StringComparison.OrdinalIgnoreCase), "결과 ISO는 4 GB를 넘습니다. NTFS 또는 exFAT 위치에서 실행해 주세요.");
            Storage.Require(drive.AvailableFreeSpace >= required, "원본 위치(" + drive.Name + ")에 약 " + (required / (1024 * 1024 * 1024) + 1) + " GB의 여유 공간이 필요합니다.");

            var results = plan.files.ToDictionary(f => f.path, f => Tuple.Create(f.target_size, f.target_sha256), StringComparer.OrdinalIgnoreCase);
            var changed = new HashSet<string>(plan.files.Select(f => f.path).Concat(new[] { plan.cache.path }), StringComparer.OrdinalIgnoreCase);
            var created = new List<string>();
            string work = Path.Combine(parent, ".r6v-work-" + Guid.NewGuid().ToString("N")), extracted = Path.Combine(work, "extracted");
            Directory.CreateDirectory(extracted);
            try
            {
                // 1) 모든 파일 꺼내기 (3% → 55%)
                message("원본 파일 꺼내는 중 (" + input.Entries.Count + "개)");
                long copied = 0;
                foreach (var entry in input.Entries.OrderBy(e => e.Value.Item1))
                {
                    bool patch = changed.Contains(entry.Key);
                    string target = Package.SafePath(extracted, entry.Key);
                    string file = patch ? Package.SafePath(work, "source/" + entry.Key) : target;
                    Directory.CreateDirectory(Path.GetDirectoryName(file));
                    using (var dst = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1 << 20))
                        input.CopyTo(entry.Key, dst, n => { copied += n; progress.Set(300 + (int)(5200L * copied / Math.Max(1, total))); });
                    if (entry.Key.Equals("default.xex", StringComparison.OrdinalIgnoreCase))
                    {
                        if (source.Kind != XboxSourceKind.Iso) CheckTitle(file, work);
                        Storage.Require(Storage.HashFile(file) == plan.xex_sha256, "지원하는 " + GameName + " 원본이 아닙니다(default.xex).\n변경되지 않은 원본을 사용해 주세요.");
                    }
                }

                // 2) 바뀔 파일에 차분 적용 (55% → 62%)
                message("한글 패치 적용 중 (" + (plan.files.Length + 1) + "개 파일)");
                int done = 0;
                foreach (var f in plan.files)
                {
                    string original = Package.SafePath(work, "source/" + f.path);
                    RequireOriginal(original, f.path, f.sha256);
                    ToolRunner.ApplyDelta(original, Package.SafePath(package, f.delta), Package.SafePath(extracted, f.path), f.target_size, f.target_sha256);
                    File.Delete(original);
                    progress.Set(5500 + 700 * ++done / plan.files.Length);
                }
                results[plan.cache.path] = PatchCacheFile(plan.cache, Package.SafePath(work, "source/" + plan.cache.path), Package.SafePath(extracted, plan.cache.path), package, work);
                message(bloom == Bloom.Original ? "음성 자막 적용 중" : "음성 자막과 블룸 " + bloom + "% 적용 중");
                PatchXex(xex, Package.SafePath(extracted, "default.xex"), package, work);
                results["default.xex"] = Tuple.Create(xex.target_size, xex.target_sha256);
                foreach (var f in plan.added)
                {
                    File.Copy(Package.SafePath(package, f.path), Package.SafePath(extracted, f.path), false);
                    results[f.path] = Tuple.Create(f.size, f.sha256);
                }
                progress.Set(6500);

                // 3) ISO (65% → 85%)
                string iso = null;
                if (outputs.Iso || outputs.God)
                {
                    message("ISO 만드는 중");
                    string partial = Path.Combine(work, "result.iso");
                    ToolRunner.Run("exiso.exe", "-q -c " + ToolRunner.Quote(extracted) + " " + ToolRunner.Quote(partial), work);
                    progress.Set(8000); message("ISO 확인 중");
                    VerifyIso(partial, plan, results);
                    if (outputs.Iso)
                    {
                        iso = AvailableFile(Path.Combine(parent, source.BaseName + "_repacked.iso"));
                        File.Move(partial, iso); created.Add(iso);
                    }
                    else iso = partial;
                }
                progress.Set(8500);

                // 4) GOD (85% → 95%)
                if (outputs.God)
                {
                    message("GOD로 변환 중");
                    string god = AvailableDirectory(Path.Combine(parent, source.BaseName + "_GOD"));
                    Directory.CreateDirectory(god); created.Add(god);
                    ToolRunner.Run("iso2god.exe", ToolRunner.Quote(iso) + " " + ToolRunner.Quote(god), work);
                    Storage.Require(Directory.GetFiles(god, "*", SearchOption.AllDirectories).Any(XboxSource.IsGodHeader), "GOD 변환 결과가 없습니다.");
                }
                progress.Set(9500);

                // 5) XEX 폴더
                if (outputs.Xex)
                {
                    message("XEX 폴더 저장 중");
                    string folder = AvailableDirectory(Path.Combine(parent, source.BaseName + "_XEX"));
                    Directory.Move(extracted, folder); created.Add(folder);
                }
                progress.Set(9900);
                return created.ToArray();
            }
            catch
            {
                foreach (string path in created) Package.TryDelete(path);
                throw;
            }
            finally { Package.TryDelete(work); }
        }

        private static void RequireOriginal(string file, string path, string sha256)
        { Storage.Require(Storage.HashFile(file) == sha256, "지원하는 " + GameName + " 원본이 아닙니다(" + path + ").\n변경되지 않은 원본을 사용해 주세요."); }

        // 시작 캐시에는 문구와 글꼴이 미리 들어 있다. 압축을 풀어 차분을 적용하고 다시 압축한 뒤, 풀어서 같은지 확인한다.
        private static Tuple<long, string> PatchCacheFile(PatchCache cache, string original, string target, string package, string work)
        {
            RequireOriginal(original, cache.path, cache.packed_sha256);
            string plain = Path.Combine(work, "cache.src"), next = Path.Combine(work, "cache.dst");
            byte[] raw = LinearCache.Decompress(File.ReadAllBytes(original));
            Storage.Require(raw.Length == cache.size && Storage.Hash(raw) == cache.sha256, "시작 캐시를 풀지 못했습니다.");
            File.WriteAllBytes(plain, raw);
            ToolRunner.ApplyDelta(plain, Package.SafePath(package, cache.delta), next, cache.target_size, cache.target_sha256);
            byte[] packed = LinearCache.Compress(File.ReadAllBytes(next), cache.header_size);
            Storage.Require(Storage.Hash(LinearCache.Decompress(packed)) == cache.target_sha256, "다시 압축한 시작 캐시가 올바르지 않습니다.");
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            File.WriteAllBytes(target, packed);
            File.Delete(original); File.Delete(plain); File.Delete(next);
            return Tuple.Create((long)packed.Length, Storage.Hash(packed));
        }

        // 확인한 원본 default.xex의 압축과 암호를 xextool로 풀고, 풀린 파일이 기준과 같으면 자막과 고른 치트의 차분을 적용한다.
        private static void PatchXex(PatchFile xex, string target, string package, string work)
        {
            string source = Path.Combine(work, "source.xex"), plain = Path.Combine(work, "plain.xex");
            File.Move(target, source); File.SetAttributes(source, FileAttributes.Normal);
            ToolRunner.Run("xextool.exe", "-c u -e u -o plain.xex source.xex", work);
            Storage.Require(File.Exists(plain) && Storage.HashFile(plain) == xex.sha256, "default.xex를 풀지 못했습니다.");
            ToolRunner.ApplyDelta(plain, Package.SafePath(package, xex.delta), target, xex.target_size, xex.target_sha256);
            File.Delete(source); File.Delete(plain);
        }

        // XEX·GOD 입력은 Title ID로 먼저 알린다. 도구가 실행되지 않으면 해시 검증으로 넘어간다.
        private void CheckTitle(string xex, string work)
        {
            if (!File.Exists(ToolRunner.PathOf("xextool.exe"))) return;
            string output;
            try { output = ToolRunner.Run("xextool.exe", "-l " + ToolRunner.Quote(xex), work); }
            catch (InvalidDataException e) { message(e.Message); return; }
            var match = Regex.Match(output, @"Title Id:\s*([0-9A-Fa-f]{8})");
            if (match.Success) Storage.Require(string.Equals(match.Groups[1].Value, TitleId, StringComparison.OrdinalIgnoreCase), GameName + " XEX가 아닙니다(Title ID " + match.Groups[1].Value.ToUpperInvariant() + ").");
        }

        // 같은 이름이 있으면 _2, _3… 으로 새로 만든다.
        internal static string AvailableFile(string desired)
        {
            if (!File.Exists(desired) && !Directory.Exists(desired)) return desired;
            string dir = Path.GetDirectoryName(desired), name = Path.GetFileNameWithoutExtension(desired), ext = Path.GetExtension(desired);
            for (int i = 2; i < 1000; i++) { string c = Path.Combine(dir, name + "_" + i + ext); if (!File.Exists(c) && !Directory.Exists(c)) return c; }
            throw new IOException("사용할 수 있는 결과 파일 이름이 없습니다: " + desired);
        }

        internal static string AvailableDirectory(string desired)
        {
            if (!File.Exists(desired) && !Directory.Exists(desired)) return desired;
            for (int i = 2; i < 1000; i++) { string c = desired + "_" + i; if (!File.Exists(c) && !Directory.Exists(c)) return c; }
            throw new IOException("사용할 수 있는 결과 폴더 이름이 없습니다: " + desired);
        }

        internal static void VerifyIso(string path, PatchManifest plan, Dictionary<string, Tuple<long, string>> results)
        {
            using (var stream = File.OpenRead(path))
            {
                Dictionary<string, Tuple<long, long>> found;
                try { found = XdvdfsReader.ReadFiles(stream); }
                catch (InvalidDataException) { throw new InvalidDataException("결과 ISO의 파일 시스템이 잘못되었습니다."); }
                Storage.Require(GameFiles(found) == plan.file_count + plan.added.Length, "결과 ISO 파일 수가 다릅니다.");
                foreach (var f in results)
                {
                    Tuple<long, long> entry;
                    Storage.Require(found.TryGetValue(f.Key, out entry) && entry.Item2 == f.Value.Item1, "결과 ISO에 파일이 없거나 크기가 다릅니다: " + f.Key);
                    Storage.Require(Storage.HashRange(stream, entry.Item1, entry.Item2, null) == f.Value.Item2, "결과 ISO 파일 해시가 다릅니다: " + f.Key);
                }
            }
        }
    }
}

