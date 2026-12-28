using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace R6VegasKoreanPatcher
{
    public sealed class MonotonicProgress
    {
        private int value;
        private readonly Action<int> report;
        public MonotonicProgress(Action<int> report) { this.report = report; }
        public int Value { get { return value; } }
        public void Set(int next)
        {
            if (next < 0) next = 0; if (next > 10000) next = 10000;
            lock (this) { if (next > value) { value = next; if (report != null) report(value); } }
        }
    }

    // 고른 치트. Mask는 Xbox판 default.xex 조합 번호(난이도 1 + AI 대원 2 + 장면 4)이다. 게임패드는 Steam판에만 있다.
    public sealed class Cheats
    {
        public bool Difficulty, Teammates, Scenes, Gamepad;
        public bool Any { get { return Difficulty || Teammates || Scenes || Gamepad; } }
        public int Mask { get { return (Difficulty ? 1 : 0) + (Teammates ? 2 : 0) + (Scenes ? 4 : 0); } }
    }

    // 블룸(빛 번짐) 세기. 100이 원래 화면이다. Xbox판은 이 다섯 단계의 default.xex만 있고, Steam판은 ini에서 0~100을 모두 쓸 수 있다.
    public static class Bloom
    {
        public const int Keep = -1, Original = 100;
        public static readonly int[] Levels = { 100, 75, 50, 25, 0 };
    }

    public static class Storage
    {
        public static readonly Encoding Utf8 = new UTF8Encoding(false, true);
        public static string Hex(byte[] b) { return BitConverter.ToString(b).Replace("-", "").ToLowerInvariant(); }
        public static string Hash(byte[] bytes) { using (var h = SHA256.Create()) return Hex(h.ComputeHash(bytes)); }
        public static string HashStream(Stream stream) { using (var h = SHA256.Create()) return Hex(h.ComputeHash(stream)); }
        public static string HashFile(string path) { using (var f = File.OpenRead(path)) return HashRange(f, 0, f.Length, null); }
        public static string HashRange(Stream stream, long offset, long length, Action<long> progress)
        {
            stream.Position = offset;
            using (var hash = SHA256.Create())
            {
                byte[] buffer = new byte[1024 * 1024]; long done = 0;
                while (done < length)
                {
                    int n = stream.Read(buffer, 0, (int)Math.Min(buffer.Length, length - done));
                    if (n == 0) throw new EndOfStreamException();
                    hash.TransformBlock(buffer, 0, n, buffer, 0); done += n;
                    if (progress != null) progress(done);
                }
                hash.TransformFinalBlock(new byte[0], 0, 0); return Hex(hash.Hash);
            }
        }
        public static T Json<T>(string text)
        {
            return new JavaScriptSerializer { MaxJsonLength = 64 * 1024 * 1024, RecursionLimit = 40 }.Deserialize<T>(text);
        }
        public static void ReadExactly(Stream source, byte[] b, int count)
        {
            int at = 0;
            while (at < count) { int n = source.Read(b, at, count - at); if (n == 0) throw new EndOfStreamException(); at += n; }
        }
        public static void Require(bool ok, string message) { if (!ok) throw new InvalidDataException(message); }
    }
}
