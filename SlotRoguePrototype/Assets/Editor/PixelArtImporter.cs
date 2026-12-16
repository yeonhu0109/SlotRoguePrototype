using UnityEditor;
using UnityEngine;

/// <summary>
/// 픽셀 아트 임포트 규칙.
/// - Assets/Art/** 텍스처: Point 필터, 무압축, 밉맵 없음, 2의 거듭제곱으로 늘리지 않음 (잘라 쓰는 좌표가 그대로 맞도록)
/// - Assets/Resources/Fonts/** 폰트: 힌팅 래스터 (픽셀 폰트를 흐리지 않게)
/// </summary>
public sealed class PixelArtImporter : AssetPostprocessor
{
    public const string ArtRoot = "Assets/Art/";
    const string FontRoot = "Assets/Resources/Fonts/";

    public override uint GetVersion() => 1;

    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith(ArtRoot)) return;
        var ti = (TextureImporter)assetImporter;
        ti.textureType = TextureImporterType.Default;
        ti.npotScale = TextureImporterNPOTScale.None;
        ti.filterMode = FilterMode.Point;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.mipmapEnabled = false;
        ti.alphaIsTransparency = true;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.isReadable = false;
    }

    void OnPreprocessAsset()
    {
        if (!assetPath.StartsWith(FontRoot)) return;
        if (assetImporter is TrueTypeFontImporter font)
            font.fontRenderingMode = FontRenderingMode.HintedRaster;
    }
}
