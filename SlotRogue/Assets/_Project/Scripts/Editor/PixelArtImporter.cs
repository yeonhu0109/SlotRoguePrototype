using UnityEditor;
using UnityEngine;

namespace SlotRogue.EditorTools
{
    /// <summary>
    /// 픽셀 아트 임포트 규칙: Art/·ThirdParty/ 아래 PNG는 스프라이트(PPU 100/6), Point 필터, 무압축, 밉맵 없음.
    /// 스프라이트 종류·PPU는 처음 임포트할 때만 정한다 (이후 분할·PPU 변경은 유지).
    /// </summary>
    public sealed class PixelArtImporter : AssetPostprocessor
    {
        const string Art = "Assets/_Project/Art/";
        const string ThirdParty = "Assets/_Project/ThirdParty/";

        public override uint GetVersion() => 1;

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Art) && !assetPath.StartsWith(ThirdParty)) return;
            var ti = (TextureImporter)assetImporter;
            ti.filterMode = FilterMode.Point;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.mipmapEnabled = false;
            ti.npotScale = TextureImporterNPOTScale.None;
            if (!assetImporter.importSettingsMissing) return; // 이미 임포트된 텍스처는 스프라이트 설정을 유지
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single; // 시트 분할은 ProjectSetup.SliceThirdParty가 따로 한다
            ti.spritePixelsPerUnit = 100f / 6f; // UI: SetNativeSize 시 1픽셀 = 캔버스 6단위 (Stage.PixelScale)
            ti.alphaIsTransparency = true;
            ti.wrapMode = TextureWrapMode.Clamp;
        }
    }
}
