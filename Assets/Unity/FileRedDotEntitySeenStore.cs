using System;
using System.IO;
using UnityEngine;

namespace RedDotFramework.Unity
{
    /// <summary>
    /// 基于本地文件的 Entity 已查看状态存储
    /// 当已查看状态可能变得较大时，请使用它代替 PlayerPrefs
    /// </summary>
    public sealed class FileRedDotEntitySeenStore : IRedDotEntitySeenStore
    {
        private readonly string _directory;
        private readonly string _prefix;

        public FileRedDotEntitySeenStore(string directory = null, string prefix = "reddot.entity.")
        {
            _directory = string.IsNullOrEmpty(directory)
                ? Path.Combine(Application.persistentDataPath, "RedDot")
                : directory;
            _prefix = prefix ?? string.Empty;
        }

        public RedDotEntitySeenState Load(string bucket)
        {
            var path = GetPath(bucket);
            try
            {
                if (!File.Exists(path))
                {
                    return null;
                }

                return RedDotEntitySeenState.Deserialize(File.ReadAllText(path));
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[RedDot] 加载 Entity 已查看状态存储失败 '{path}': {exception.Message}");
                return null;
            }
        }

        public void Save(string bucket, RedDotEntitySeenState state)
        {
            var path = GetPath(bucket);
            try
            {
                if (state == null)
                {
                    if (File.Exists(path))
                    {
                        File.Delete(path);
                    }

                    return;
                }

                var parent = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(parent))
                {
                    Directory.CreateDirectory(parent);
                }

                File.WriteAllText(path, state.Serialize());
            }
            catch (Exception exception)
            {
                Debug.LogError($"[RedDot] 保存 Entity 已查看状态存储失败 '{path}': {exception.Message}");
            }
        }

        public void Clear(string bucket)
        {
            var path = GetPath(bucket);
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[RedDot] 清空 Entity 已查看状态存储失败 '{path}': {exception.Message}");
            }
        }

        private string GetPath(string bucket)
        {
            return Path.Combine(_directory, _prefix + Sanitize(bucket) + ".txt");
        }

        private static string Sanitize(string bucket)
        {
            if (string.IsNullOrEmpty(bucket))
            {
                return "default";
            }

            var chars = bucket.ToCharArray();
            for (var i = 0; i < chars.Length; i++)
            {
                var c = chars[i];
                var valid = (c >= 'a' && c <= 'z')
                            || (c >= 'A' && c <= 'Z')
                            || (c >= '0' && c <= '9')
                            || c == '_'
                            || c == '-';
                if (!valid)
                {
                    chars[i] = '_';
                }
            }

            return new string(chars);
        }
    }
}
