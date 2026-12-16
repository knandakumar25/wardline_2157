// PixelSpace: the one place where the original coordinates become Unity coordinates
// (Wardline 2157 Unity conversion, Phase 1; conventions in docs/PARITY_HARNESS.md).
//
// The original game measures the world in pixels with +Y pointing down. Unity measures in units
// with +Y pointing up. Every ported coordinate keeps its original original numbers in the source and
// passes through this class, so a level's AddPlatform(-100, 600, 1200, 700) stays readable and
// comparable with the original file line by line.
//
// This file has no engine dependency so it compiles in plain .NET (tested by PixelSpace.Tests)
// and in Unity. Inside Unity, UNITY_5_3_OR_NEWER adds Vector2/Vector3/Rect overloads.
#if UNITY_5_3_OR_NEWER
using UnityEngine;
#endif

namespace AxiomForce.Parity
{
    /// <summary>A plain 2D value (x, y) used where no engine vector type is available.</summary>
    public readonly struct Float2
    {
        /// <summary>Horizontal component.</summary>
        public readonly float X;
        /// <summary>Vertical component.</summary>
        public readonly float Y;

        /// <summary>Creates a value from its two components.</summary>
        public Float2(float x, float y) { X = x; Y = y; }

        /// <inheritdoc />
        public override string ToString() => $"({X}, {Y})";
    }

    /// <summary>Unity RectTransform values equivalent to one original Control's anchors and offsets.</summary>
    public readonly struct UnityRectLayout
    {
        /// <summary>RectTransform.anchorMin.</summary>
        public readonly Float2 AnchorMin;
        /// <summary>RectTransform.anchorMax.</summary>
        public readonly Float2 AnchorMax;
        /// <summary>RectTransform.offsetMin (pixels on a 1920x1080 reference canvas).</summary>
        public readonly Float2 OffsetMin;
        /// <summary>RectTransform.offsetMax (pixels on a 1920x1080 reference canvas).</summary>
        public readonly Float2 OffsetMax;

        /// <summary>Creates the layout from its four parts.</summary>
        public UnityRectLayout(Float2 anchorMin, Float2 anchorMax, Float2 offsetMin, Float2 offsetMax)
        {
            AnchorMin = anchorMin; AnchorMax = anchorMax; OffsetMin = offsetMin; OffsetMax = offsetMax;
        }
    }

    /// <summary>
    /// Converts the original 2D world and UI values to Unity. World: 1 Unity unit = 100 game pixels,
    /// Y flipped. UI: canvas units stay pixels (CanvasScaler reference 1920x1080), anchors and
    /// offsets are mirrored vertically because the original measures from the top and Unity from the bottom.
    /// </summary>
    public static class PixelSpace
    {
        /// <summary>game pixels per Unity world unit. Sprites import at the same pixels-per-unit.</summary>
        public const float PixelsPerUnit = 100f;

        /// <summary>The original physics/process rate the port runs at (Time.fixedDeltaTime = 1/60).</summary>
        public const int TicksPerSecond = 60;

        /// <summary>A world point or position: divide by 100 and flip Y.</summary>
        public static Float2 Point(float pixelX, float pixelY) =>
            new Float2(pixelX / PixelsPerUnit, -pixelY / PixelsPerUnit);

        /// <summary>Inverse of <see cref="Point"/>: Unity world units back to game pixels.</summary>
        public static Float2 PointToPixels(float unityX, float unityY) =>
            new Float2(unityX * PixelsPerUnit, -unityY * PixelsPerUnit);

        /// <summary>A velocity or offset (pixels per second, or pixels): same rule as a point.</summary>
        public static Float2 Vector(float pixelX, float pixelY) => Point(pixelX, pixelY);

        /// <summary>A size (width, height): divide by 100, never flipped (sizes are not directions).</summary>
        public static Float2 Size(float pixelWidth, float pixelHeight) =>
            new Float2(pixelWidth / PixelsPerUnit, pixelHeight / PixelsPerUnit);

        /// <summary>A scalar distance or speed in pixels: divide by 100.</summary>
        public static float Length(float pixelValue) => pixelValue / PixelsPerUnit;

        /// <summary>
        /// A 2D rotation. The original radians turn clockwise on screen (Y down); Unity Z degrees turn
        /// anticlockwise (Y up). Same visual angle = negate and convert to degrees.
        /// </summary>
        public static float RotationDegrees(float pixelRadians) =>
            -pixelRadians * (180f / (float)System.Math.PI);

        /// <summary>
        /// An original Rect2 (top-left x, y and size w, h, Y down) as a Unity rect
        /// (bottom-left xMin, yMin and size, Y up), in world units.
        /// </summary>
        public static (float xMin, float yMin, float width, float height) Rect(float x, float y, float w, float h) =>
            (x / PixelsPerUnit, -(y + h) / PixelsPerUnit, w / PixelsPerUnit, h / PixelsPerUnit);

        /// <summary>
        /// The centre of an original Rect2, as a Unity world point. CodeLevel platforms are given by
        /// top-left and size; Unity colliders and sprites are placed by centre.
        /// </summary>
        public static Float2 RectCenter(float x, float y, float w, float h) => Point(x + w / 2f, y + h / 2f);

        /// <summary>
        /// An original Control's anchors (0..1, measured from the top-left) and offsets (pixels, Y down)
        /// as Unity RectTransform anchors and offsets (measured from the bottom-left, Y up).
        /// </summary>
        public static UnityRectLayout Control(
            float anchorLeft, float anchorTop, float anchorRight, float anchorBottom,
            float offsetLeft, float offsetTop, float offsetRight, float offsetBottom) =>
            new UnityRectLayout(
                new Float2(anchorLeft, 1f - anchorBottom),
                new Float2(anchorRight, 1f - anchorTop),
                new Float2(offsetLeft, -offsetBottom),
                new Float2(offsetRight, -offsetTop));

        /// <summary>The original frames (60 per second) to seconds.</summary>
        public static float FramesToSeconds(int frames) => frames / (float)TicksPerSecond;

#if UNITY_5_3_OR_NEWER
        /// <summary>Unity overload of <see cref="Point"/>, z = 0.</summary>
        public static Vector3 ToUnity(Vector2 pixelPoint) => new Vector3(pixelPoint.x / PixelsPerUnit, -pixelPoint.y / PixelsPerUnit, 0f);

        /// <summary>Unity overload of <see cref="Size"/>.</summary>
        public static Vector2 SizeToUnity(Vector2 pixelSize) => pixelSize / PixelsPerUnit;

        /// <summary>Unity overload of <see cref="Rect"/>.</summary>
        public static UnityEngine.Rect RectToUnity(float x, float y, float w, float h)
        {
            var r = Rect(x, y, w, h);
            return new UnityEngine.Rect(r.xMin, r.yMin, r.width, r.height);
        }
#endif
    }
}
