using UnityEditor;
using UnityEngine;

namespace CardGame.EditorTools
{
    /// <summary>
    /// 美术贴图导入守则（2026-12-10 总结的坑）。
    ///
    /// 事故：我们之前自己手写 .meta，guid 用 base64.b64encode(os.urandom(32)) 生成，正好 44 个字符。
    /// 而引擎只认两种 guid：32 字符 hex（Unity 标准）和 56 字符 base64（Tuanjie 原生）。
    /// 44 字符两边都不认 → 日志报 "does not have a valid GUID ... will be ignored" → 贴图被整个忽略，
    /// Resources.Load 一律返回 null，于是"效果图好好的，一进游戏就看不到"。差分图不换也是同一个原因。
    ///
    /// 这里做两件事：
    /// 1) Resources/Art 下的 PNG 第一次导入时自动按 Sprite 设置，以后不必再手写 .meta；
    /// 2) 编辑器加载时自检关键贴图，导入类型不对就改回来并重导，结果打到 Console（方便看日志确认）。
    /// </summary>
    public class ArtTexturePostprocessor : AssetPostprocessor
    {
        private const string ArtRoot = "Assets/Resources/Art/";

        private void OnPreprocessTexture()
        {
            if (string.IsNullOrEmpty(assetPath)) return;
            if (!assetPath.Replace('\\', '/').StartsWith(ArtRoot)) return;
            TextureImporter importer = assetImporter as TextureImporter;
            if (importer == null || !importer.importSettingsMissing) return;
            ApplySpriteSettings(importer);
        }

        public static void ApplySpriteSettings(TextureImporter importer)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.maxTextureSize = 2048;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.spritePixelsPerUnit = 100f;
        }
    }

    public static class ArtAssetGuard
    {
        // 主界面/战斗最依赖的几张，缺一张就是黑屏或旧图
        private static readonly string[] MustBeSprite =
        {
            "Assets/Resources/Art/UI/menu_hero.png",
            "Assets/Resources/Art/select_bg.png",
            "Assets/Resources/Art/Player/qingdao_poster.png",
            "Assets/Resources/Art/Player/jiepou_poster.png",
            "Assets/Resources/Art/Player/qingdao_hit.png",
            "Assets/Resources/Art/Player/jiepou_hit.png",
        };

        [InitializeOnLoadMethod]
        private static void Boot()
        {
            EditorApplication.delayCall += Run;
        }

        private static void Run()
        {
            int ok = 0, fixedCount = 0, missing = 0;
            foreach (string path in MustBeSprite)
            {
                TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null)
                {
                    missing++;
                    Debug.LogError("[美术自检] 没导入（被引擎忽略了？检查 .meta 的 guid 是否为 32 位 hex）：" + path);
                    continue;
                }
                if (ti.textureType != TextureImporterType.Sprite)
                {
                    ArtTexturePostprocessor.ApplySpriteSettings(ti);
                    ti.SaveAndReimport();
                    fixedCount++;
                    Debug.Log("[美术自检] 已把导入类型改回 Sprite：" + path);
                }
                else ok++;
            }
            Debug.Log("[美术自检] 完成：OK " + ok + " / 修正 " + fixedCount + " / 缺失 " + missing);
        }
    }
}
