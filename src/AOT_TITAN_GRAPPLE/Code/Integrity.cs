using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace AotWings
{
    /// <summary>
    /// 防篡改校验。
    ///
    /// 发布版里每个 .cs 都记了 SHA-256 指纹，启动时逐个比对。任何一个文件被改动、
    /// 增删，或者清单本身对不上，都判定为篡改。这一层挡不住真正想改的人（源码就在
    /// 那里），它挡住的是随手改一个数值就想当自己模组发出去的人，以及把别人的包
    /// 拆开改个名字挂上来的情况。
    ///
    /// 判定失败时不做降级：模组直接退出，避免被改动过的逻辑继续跑。
    /// </summary>
    internal static class Integrity
    {
        /// <summary>
        /// 由 tools/build-manifest.py 生成的内嵌清单。每行一项：
        /// 文件名、制表符、SHA-256 十六进制。
        ///
        /// 工作区里保留 DEV 标记，打包脚本才会把真实指纹写进来。DEV 表示这是开发版，
        /// 校验直接放行。
        /// </summary>
        private const string Manifest = @"DEV";

        /// <summary>
        /// 校验结果。只在启动时算一次。
        /// </summary>
        internal static bool Verified { get; private set; }

        /// <summary>
        /// 出问题的文件，用于日志。
        /// </summary>
        internal static readonly List<string> Failures = new List<string>();

        /// <summary>
        /// 逐个比对发布目录下的源码文件。
        /// </summary>
        internal static bool Check()
        {
            Failures.Clear();
            // 工作区里是 DEV 占位，不是发布版，不拦。
            if (string.IsNullOrEmpty(Manifest) || Manifest == "DEV")
            {
                Verified = true;
                return true;
            }
            string folder = Path.Combine(Main.Folder ?? "", "Code");
            if (!Directory.Exists(folder))
            {
                Failures.Add("Code 目录不存在");
                Verified = false;
                return false;
            }

            var expected = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string row in Manifest.Split('\n'))
            {
                string line = row.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                int tab = line.IndexOf('\t');
                if (tab <= 0) { Failures.Add("清单格式错误：" + line); continue; }
                expected[line.Substring(0, tab)] = line.Substring(tab + 1).Trim();
            }

            foreach (var pair in expected)
            {
                string path = Path.Combine(folder, pair.Key);
                if (!File.Exists(path)) { Failures.Add("缺失：" + pair.Key); continue; }
                string actual = Hash(File.ReadAllBytes(path));
                if (!string.Equals(actual, pair.Value, StringComparison.OrdinalIgnoreCase))
                    Failures.Add("被改动：" + pair.Key);
            }

            // 多出来的文件同样算篡改：往 Code 里塞新脚本可以绕开上面的比对。
            foreach (string file in Directory.GetFiles(folder, "*.cs"))
            {
                string name = Path.GetFileName(file);
                if (!expected.ContainsKey(name)) Failures.Add("多出：" + name);
            }

            Verified = Failures.Count == 0;
            return Verified;
        }

        /// <summary>
        /// 校验失败时的收尾。
        ///
        /// 先写日志说明是哪个文件，再把游戏关掉。不弹窗、不降级，因为被改过的
        /// 代码继续跑比直接停下更危险。
        /// </summary>
        internal static void Abort()
        {
            foreach (string failure in Failures) Main.LogError("AOT 防篡改校验失败 · " + failure);
            Main.LogError("AOT 模组文件已被修改，游戏将退出。");
            Application.Quit();
        }

        private static string Hash(byte[] data)
        {
            using (var sha = SHA256.Create())
            {
                byte[] digest = sha.ComputeHash(data);
                var text = new StringBuilder(digest.Length * 2);
                foreach (byte b in digest) text.Append(b.ToString("x2"));
                return text.ToString();
            }
        }
    }
}
