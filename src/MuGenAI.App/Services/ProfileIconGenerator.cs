using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using Avalonia.Controls;
using MuGenAI.Core.Models;
using AvaloniaBitmap = Avalonia.Media.Imaging.Bitmap;

namespace MuGenAI.App.Services;

// Renders crisp per-profile and split-workspace taskbar icons:
// Original Muse / Gemini / ChatGPT / Grok brand logo centered inside a thin circular badge-colored ring on a transparent background.
public static class ProfileIconGenerator
{
    private static readonly int[] IcoSizes = [16, 24, 32, 48, 64];
    private static readonly Color MuseBrandBlue = Color.FromArgb(255, 88, 166, 255);     // #58a6ff
    private static readonly Color ChatGptBrandGreen = Color.FromArgb(255, 16, 163, 127); // #10a37f
    private static readonly Color GrokBrandWhite = Color.FromArgb(255, 230, 237, 243);   // #e6edf3

    public static WindowIcon CreateWindowIcon(AccountProfile primary, AccountProfile? secondary = null)
    {
        using var bmp = RenderIconBitmap(primary, secondary, size: 64);
        using var ms = new MemoryStream();
        bmp.Save(ms, ImageFormat.Png);
        ms.Position = 0;
        return new WindowIcon(new AvaloniaBitmap(ms));
    }

    // Exports a crisp transparent PNG (logo + circular badge-colored ring) for Windows Toast Notifications.
    public static bool TryWriteToastPngFile(string pngPath, AccountProfile primary, AccountProfile? secondary = null, int size = 128)
    {
        try
        {
            var dir = Path.GetDirectoryName(pngPath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            var tempPath = pngPath + ".tmp";
            using (var bmp = RenderIconBitmap(primary, secondary, Math.Clamp(size, 48, 256)))
            {
                bmp.Save(tempPath, ImageFormat.Png);
            }

            File.Move(tempPath, pngPath, overwrite: true);
            return true;
        }
        catch
        {
            return false;
        }
    }

    // Writes a multi-size PNG-in-ICO file so Windows Taskbar and Pin-to-Taskbar stay sharp at every DPI.
    public static bool TryWriteIcoFile(string icoPath, AccountProfile primary, AccountProfile? secondary = null)
    {
        try
        {
            var dir = Path.GetDirectoryName(icoPath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            var pngFrames = new List<(int Size, byte[] Data)>(IcoSizes.Length);
            foreach (var size in IcoSizes)
            {
                using var bmp = RenderIconBitmap(primary, secondary, size);
                using var ms = new MemoryStream();
                bmp.Save(ms, ImageFormat.Png);
                pngFrames.Add((size, ms.ToArray()));
            }

            var tempPath = icoPath + ".tmp";
            using (var fs = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var writer = new BinaryWriter(fs))
            {
                // ICONDIR header (6 bytes)
                writer.Write((ushort)0); // Reserved
                writer.Write((ushort)1); // Type: ICO
                writer.Write((ushort)pngFrames.Count);

                var dataOffset = 6 + (16 * pngFrames.Count);
                foreach (var (size, data) in pngFrames)
                {
                    writer.Write((byte)(size >= 256 ? 0 : size));
                    writer.Write((byte)(size >= 256 ? 0 : size));
                    writer.Write((byte)0);  // Palette
                    writer.Write((byte)0);  // Reserved
                    writer.Write((ushort)1);  // Color planes
                    writer.Write((ushort)32); // Bits per pixel
                    writer.Write((uint)data.Length);
                    writer.Write((uint)dataOffset);
                    dataOffset += data.Length;
                }

                foreach (var (_, data) in pngFrames)
                    writer.Write(data);
            }

            File.Move(tempPath, icoPath, overwrite: true);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static Bitmap RenderIconBitmap(AccountProfile primary, AccountProfile? secondary, int size)
    {
        var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.CompositingQuality = CompositingQuality.HighQuality;
        g.Clear(Color.Transparent);

        var outerPad = Math.Max(0.8f, size * 0.025f);
        var ringThickness = Math.Max(1.6f, size * 0.082f);
        var ringInset = outerPad + (ringThickness / 2f);
        var ringDiameter = size - (ringInset * 2f);
        var ringRect = new RectangleF(ringInset, ringInset, ringDiameter, ringDiameter);

        var innerDiameter = size - (2f * (outerPad + ringThickness));
        var centerX = size / 2f;
        var centerY = size / 2f;

        if (secondary is null)
        {
            var badgeColor = ParseBadgeColor(primary.AccentColor, primary.ServiceId);
            using (var ringPen = new Pen(badgeColor, ringThickness))
                g.DrawEllipse(ringPen, ringRect);

            var scale = primary.ServiceId switch
            {
                ServiceId.Gemini => 0.82f,
                ServiceId.Grok => 0.68f,
                _ => 0.78f
            };
            var glyphSize = innerDiameter * scale;
            var glyphBox = new RectangleF(
                centerX - (glyphSize / 2f),
                centerY - (glyphSize / 2f),
                glyphSize,
                glyphSize);

            DrawOriginalServiceLogo(g, primary.ServiceId, glyphBox);
        }
        else
        {
            var leftColor = ParseBadgeColor(primary.AccentColor, primary.ServiceId);
            var rightColor = ParseBadgeColor(secondary.AccentColor, secondary.ServiceId);

            // Split circular ring: left half arc = primary badge color, right half arc = secondary badge color
            using (var leftPen = new Pen(leftColor, ringThickness) { StartCap = LineCap.Flat, EndCap = LineCap.Flat })
                g.DrawArc(leftPen, ringRect, startAngle: 94f, sweepAngle: 172f);

            using (var rightPen = new Pen(rightColor, ringThickness) { StartCap = LineCap.Flat, EndCap = LineCap.Flat })
                g.DrawArc(rightPen, ringRect, startAngle: 274f, sweepAngle: 172f);

            var miniSize = innerDiameter * 0.44f;
            var offsetX = innerDiameter * 0.22f;

            var leftBox = new RectangleF(
                (centerX - offsetX) - (miniSize / 2f),
                centerY - (miniSize / 2f),
                miniSize,
                miniSize);
            var rightBox = new RectangleF(
                (centerX + offsetX) - (miniSize / 2f),
                centerY - (miniSize / 2f),
                miniSize,
                miniSize);

            DrawOriginalServiceLogo(g, primary.ServiceId, leftBox);
            DrawOriginalServiceLogo(g, secondary.ServiceId, rightBox);
        }

        return bmp;
    }

    private static void DrawOriginalServiceLogo(Graphics g, ServiceId serviceId, RectangleF box)
    {
        switch (serviceId)
        {
            case ServiceId.Gemini:
                DrawOriginalGeminiLogo(g, box);
                break;
            case ServiceId.ChatGpt:
                DrawOriginalChatGptLogo(g, box);
                break;
            case ServiceId.Grok:
                DrawOriginalGrokLogo(g, box);
                break;
            default:
                DrawOriginalMuseLogo(g, box);
                break;
        }
    }

    // Reproduces Assets/Icons/gemini.svg (4-color Google Gemini radial gradients over #4285F4 base).
    private static void DrawOriginalGeminiLogo(Graphics g, RectangleF box)
    {
        using var starPath = BuildGeminiPath(box);

        var state = g.Save();
        g.SetClip(starPath);

        using (var baseBrush = new SolidBrush(Color.FromArgb(255, 66, 133, 244))) // #4285F4
            g.FillPath(baseBrush, starPath);

        // Top red radial glow (#EA4335, cx=0.50, cy=0.06, r=0.62)
        FillRadialOverlay(g, box, 0.50f, 0.06f, 0.62f,
            Color.FromArgb(255, 234, 67, 53),
            midStopFromCenter: 0.55f,
            midColor: Color.FromArgb(184, 234, 67, 53),
            outerTransparent: Color.FromArgb(0, 234, 67, 53));

        // Left yellow radial glow (#FBBC05, cx=0.08, cy=0.50, r=0.58)
        FillRadialOverlay(g, box, 0.08f, 0.50f, 0.58f,
            Color.FromArgb(255, 251, 188, 5),
            midStopFromCenter: 0.52f,
            midColor: Color.FromArgb(199, 251, 188, 5),
            outerTransparent: Color.FromArgb(0, 251, 188, 5));

        // Bottom green radial glow (#34A853, cx=0.50, cy=0.94, r=0.60)
        FillRadialOverlay(g, box, 0.50f, 0.94f, 0.60f,
            Color.FromArgb(255, 52, 168, 83),
            midStopFromCenter: 0.52f,
            midColor: Color.FromArgb(199, 52, 168, 83),
            outerTransparent: Color.FromArgb(0, 52, 168, 83));

        // Right blue radial glow (#3186FF -> #4285F4, cx=0.80, cy=0.52, r=0.65)
        FillRadialOverlay(g, box, 0.80f, 0.52f, 0.65f,
            Color.FromArgb(255, 49, 134, 255),
            midStopFromCenter: 0.60f,
            midColor: Color.FromArgb(217, 66, 133, 244),
            outerTransparent: Color.FromArgb(0, 66, 133, 244));

        g.Restore(state);
    }

    private static void FillRadialOverlay(
        Graphics g,
        RectangleF box,
        float cxNorm,
        float cyNorm,
        float rNorm,
        Color centerColor,
        float midStopFromCenter,
        Color midColor,
        Color outerTransparent)
    {
        var cx = box.X + (cxNorm * box.Width);
        var cy = box.Y + (cyNorm * box.Height);
        var r = rNorm * Math.Max(box.Width, box.Height);

        using var circlePath = new GraphicsPath();
        circlePath.AddEllipse(cx - r, cy - r, r * 2f, r * 2f);

        using var brush = new PathGradientBrush(circlePath)
        {
            CenterPoint = new PointF(cx, cy),
            InterpolationColors = new ColorBlend
            {
                Positions = [0f, Math.Clamp(1f - midStopFromCenter, 0.05f, 0.95f), 1f],
                Colors = [outerTransparent, midColor, centerColor]
            }
        };

        g.FillPath(brush, circlePath);
    }

    // Reproduces Assets/Icons/muse.svg in its original MuGenAI AccentBlue (#58a6ff).
    private static void DrawOriginalMuseLogo(Graphics g, RectangleF box)
    {
        using var path = BuildMusePath(box);
        var strokeWidth = Math.Max(1.5f, box.Width * (2.85f / 24f));

        using var pen = new Pen(MuseBrandBlue, strokeWidth)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round
        };
        g.DrawPath(pen, path);
    }

    // Reproduces the 6-fold OpenAI / ChatGPT blossom emblem in official brand emerald (#10a37f).
    private static void DrawOriginalChatGptLogo(Graphics g, RectangleF box)
    {
        var scale = Math.Min(box.Width, box.Height) / 24f;
        var cx = box.X + (box.Width / 2f);
        var cy = box.Y + (box.Height / 2f);
        var strokeWidth = Math.Max(1.1f, 1.55f * scale);

        // Single petal centerline in 24x24 coordinates centered at (0, 0), rotated 6x by 60 deg.
        // Outer semicircle centered at (1.26, 5.93) with radius 5.25, tangent to vertical line x = 6.51.
        const float arcCx = 1.26f;
        const float arcCy = 5.93f;
        const float arcR = 5.25f;

        using var petalPath = new GraphicsPath();
        // Vertical outer leg going down into the semicircle
        petalPath.AddLine(
            new PointF((arcCx + arcR) * scale, 0.115f * scale),
            new PointF((arcCx + arcR) * scale, arcCy * scale));
        // Semicircular outer lobe sweeping clockwise (0 deg -> 141.84 deg) to meet the 60-deg diagonal tangent cleanly
        petalPath.AddArc(
            (arcCx - arcR) * scale,
            (arcCy - arcR) * scale,
            arcR * 2f * scale,
            arcR * 2f * scale,
            startAngle: 0f,
            sweepAngle: 141.84f);
        // Inner straight leg running diagonally up-right to the center hexagon side, then straight up
        petalPath.AddLine(
            new PointF(3.155f * scale, 5.695f * scale),
            new PointF(3.155f * scale, -1.82f * scale));

        using var pen = new Pen(ChatGptBrandGreen, strokeWidth)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round
        };

        var state = g.Save();
        g.TranslateTransform(cx, cy);
        for (var i = 0; i < 6; i++)
        {
            g.DrawPath(pen, petalPath);
            g.RotateTransform(60f);
        }
        g.Restore(state);
    }

    // Reproduces Assets/Icons/grok.svg (xAI Grok orbital-slash emblem in crisp white #e6edf3 with subtle dark outline for light/dark taskbar legibility).
    private static void DrawOriginalGrokLogo(Graphics g, RectangleF box)
    {
        using var path = BuildGrokPath(box);
        var outlineWidth = Math.Max(0.75f, Math.Min(box.Width, box.Height) * 0.032f);
        using (var outlinePen = new Pen(Color.FromArgb(165, 13, 17, 23), outlineWidth) { LineJoin = LineJoin.Round })
            g.DrawPath(outlinePen, path);

        using var brush = new SolidBrush(GrokBrandWhite);
        g.FillPath(brush, path);
    }

    private static GraphicsPath BuildGrokPath(RectangleF box)
    {
        var scale = Math.Min(box.Width, box.Height) / 24f;
        var ox = box.X + ((box.Width - (24f * scale)) / 2f);
        var oy = box.Y + ((box.Height - (24f * scale)) / 2f);
        PointF P(float x, float y) => new(ox + (x * scale), oy + (y * scale));

        var path = new GraphicsPath(FillMode.Alternate);

        // Subpath 1: Lower-right orbital crescent & upper-right slash spear
        path.StartFigure();
        var cx = 9.27f;
        var cy = 15.29f;
        AddRelLine(path, P, ref cx, ref cy, 7.978f, -5.897f);
        AddRelCubic(path, P, ref cx, ref cy, 0.391f, -0.29f, 0.95f, -0.177f, 1.137f, 0.272f);
        AddRelCubic(path, P, ref cx, ref cy, 0.98f, 2.369f, 0.542f, 5.215f, -1.41f, 7.169f);
        AddRelCubic(path, P, ref cx, ref cy, -1.951f, 1.954f, -4.667f, 2.382f, -7.149f, 1.406f);
        AddRelLine(path, P, ref cx, ref cy, -2.711f, 1.257f);
        AddRelCubic(path, P, ref cx, ref cy, 3.889f, 2.661f, 8.611f, 2.003f, 11.562f, -0.953f);
        AddRelCubic(path, P, ref cx, ref cy, 2.341f, -2.344f, 3.066f, -5.539f, 2.388f, -8.42f);
        AddRelLine(path, P, ref cx, ref cy, 0.006f, 0.007f);
        AddRelCubic(path, P, ref cx, ref cy, -0.983f, -4.232f, 0.242f, -5.924f, 2.75f, -9.383f);
        AddRelCubic(path, P, ref cx, ref cy, 0.06f, -0.082f, 0.12f, -0.164f, 0.179f, -0.248f);
        AddRelLine(path, P, ref cx, ref cy, -3.301f, 3.305f);
        AddRelLine(path, P, ref cx, ref cy, 0f, -0.01f);
        path.AddLine(P(cx, cy), P(9.267f, 15.292f));
        path.CloseFigure();

        // Subpath 2: Upper-left orbital arc & lower-left tail
        path.StartFigure();
        cx = 7.623f;
        cy = 16.723f;
        AddRelCubic(path, P, ref cx, ref cy, -2.792f, -2.67f, -2.31f, -6.801f, 0.071f, -9.184f);
        AddRelCubic(path, P, ref cx, ref cy, 1.761f, -1.763f, 4.647f, -2.483f, 7.166f, -1.425f);
        AddRelLine(path, P, ref cx, ref cy, 2.705f, -1.25f);
        AddCircularSvgArc(path, ox, oy, scale, ref cx, ref cy, 7.808f, cx - 1.829f, cy - 1f, largeArc: false, sweep: false);
        AddCircularSvgArc(path, ox, oy, scale, ref cx, ref cy, 8.975f, 5.984f, 5.83f, largeArc: false, sweep: false);
        AddRelCubic(path, P, ref cx, ref cy, -2.533f, 2.536f, -3.33f, 6.436f, -1.962f, 9.764f);
        AddRelCubic(path, P, ref cx, ref cy, 1.022f, 2.487f, -0.653f, 4.246f, -2.34f, 6.022f);
        AddRelCubic(path, P, ref cx, ref cy, -0.599f, 0.63f, -1.199f, 1.259f, -1.682f, 1.925f);
        AddRelLine(path, P, ref cx, ref cy, 7.62f, -6.815f);
        path.CloseFigure();

        return path;
    }

    private static void AddRelLine(GraphicsPath path, Func<float, float, PointF> map, ref float x, ref float y, float dx, float dy)
    {
        var nx = x + dx;
        var ny = y + dy;
        path.AddLine(map(x, y), map(nx, ny));
        x = nx;
        y = ny;
    }

    private static void AddRelCubic(
        GraphicsPath path,
        Func<float, float, PointF> map,
        ref float x,
        ref float y,
        float dx1,
        float dy1,
        float dx2,
        float dy2,
        float dx,
        float dy)
    {
        var nx = x + dx;
        var ny = y + dy;
        path.AddBezier(
            map(x, y),
            map(x + dx1, y + dy1),
            map(x + dx2, y + dy2),
            map(nx, ny));
        x = nx;
        y = ny;
    }

    // Converts a circular SVG arc (rx == ry == radius, rotation == 0) to GDI+ AddArc using SVG 1.1 F.6.5 endpoint-to-center parameterization.
    private static void AddCircularSvgArc(
        GraphicsPath path,
        float ox,
        float oy,
        float scale,
        ref float x1,
        ref float y1,
        float radius,
        float x2,
        float y2,
        bool largeArc,
        bool sweep)
    {
        var dx = (x1 - x2) / 2.0;
        var dy = (y1 - y2) / 2.0;
        var d2 = (dx * dx) + (dy * dy);
        if (d2 < 1e-9)
        {
            x1 = x2;
            y1 = y2;
            return;
        }

        var r = Math.Max(Math.Abs((double)radius), Math.Sqrt(d2));
        var factor = Math.Sqrt(Math.Max(0.0, ((r * r) - d2) / d2));
        if (largeArc == sweep)
            factor = -factor;

        var cx = (factor * dy) + ((x1 + x2) / 2.0);
        var cy = (-factor * dx) + ((y1 + y2) / 2.0);

        var startDeg = Math.Atan2(y1 - cy, x1 - cx) * (180.0 / Math.PI);
        var endDeg = Math.Atan2(y2 - cy, x2 - cx) * (180.0 / Math.PI);
        var sweepDeg = endDeg - startDeg;
        if (sweep && sweepDeg < 0)
            sweepDeg += 360.0;
        else if (!sweep && sweepDeg > 0)
            sweepDeg -= 360.0;

        var rectX = ox + (float)((cx - r) * scale);
        var rectY = oy + (float)((cy - r) * scale);
        var diam = (float)(2.0 * r * scale);
        path.AddArc(rectX, rectY, diam, diam, (float)startDeg, (float)sweepDeg);

        x1 = x2;
        y1 = y2;
    }

    private static GraphicsPath BuildGeminiPath(RectangleF box)
    {
        PointF P(float x, float y) => new(
            box.X + (x / 24f * box.Width),
            box.Y + (y / 24f * box.Height));

        var path = new GraphicsPath();
        path.AddBezier(P(12f, 0.8f), P(12.55f, 0.8f), P(12.88f, 1.38f), P(13.38f, 2.86f));
        path.AddBezier(P(13.38f, 2.86f), P(14.72f, 6.82f), P(17.18f, 9.28f), P(21.14f, 10.62f));
        path.AddBezier(P(21.14f, 10.62f), P(22.62f, 11.12f), P(23.2f, 11.45f), P(23.2f, 12f));
        path.AddBezier(P(23.2f, 12f), P(23.2f, 12.55f), P(22.62f, 12.88f), P(21.14f, 13.38f));
        path.AddBezier(P(21.14f, 13.38f), P(17.18f, 14.72f), P(14.72f, 17.18f), P(13.38f, 21.14f));
        path.AddBezier(P(13.38f, 21.14f), P(12.88f, 22.62f), P(12.55f, 23.2f), P(12f, 23.2f));
        path.AddBezier(P(12f, 23.2f), P(11.45f, 23.2f), P(11.12f, 22.62f), P(10.62f, 21.14f));
        path.AddBezier(P(10.62f, 21.14f), P(9.28f, 17.18f), P(6.82f, 14.72f), P(2.86f, 13.38f));
        path.AddBezier(P(2.86f, 13.38f), P(1.38f, 12.88f), P(0.8f, 12.55f), P(0.8f, 12f));
        path.AddBezier(P(0.8f, 12f), P(0.8f, 11.45f), P(1.38f, 11.12f), P(2.86f, 10.62f));
        path.AddBezier(P(2.86f, 10.62f), P(6.82f, 9.28f), P(9.28f, 6.82f), P(10.62f, 2.86f));
        path.AddBezier(P(10.62f, 2.86f), P(11.12f, 1.38f), P(11.45f, 0.8f), P(12f, 0.8f));
        path.CloseFigure();
        return path;
    }

    private static GraphicsPath BuildMusePath(RectangleF box)
    {
        PointF P(float x, float y) => new(
            box.X + (x / 24f * box.Width),
            box.Y + (y / 24f * box.Height));

        var path = new GraphicsPath();
        path.AddBezier(P(1.7f, 10.8f), P(3.1f, 8.5f), P(5.0f, 5.3f), P(6.0f, 5.3f));
        path.AddBezier(P(6.0f, 5.3f), P(6.9f, 5.3f), P(4.0f, 18.7f), P(4.7f, 18.7f));
        path.AddBezier(P(4.7f, 18.7f), P(5.6f, 18.7f), P(10.8f, 6.5f), P(12.2f, 6.5f));
        path.AddBezier(P(12.2f, 6.5f), P(13.2f, 6.5f), P(10.6f, 18.7f), P(11.5f, 18.7f));
        path.AddBezier(P(11.5f, 18.7f), P(12.4f, 18.7f), P(16.8f, 8.9f), P(18.0f, 8.9f));
        path.AddBezier(P(18.0f, 8.9f), P(18.9f, 8.9f), P(17.0f, 18.8f), P(18.0f, 18.8f));
        path.AddBezier(P(18.0f, 18.8f), P(19.1f, 18.8f), P(21.0f, 15.4f), P(22.3f, 13.2f));
        return path;
    }

    private static Color ParseBadgeColor(string? hex, ServiceId fallbackService)
    {
        var normalized = ProfileColorPalette.NormalizeColor(hex, fallbackService);
        try
        {
            return ColorTranslator.FromHtml(normalized);
        }
        catch
        {
            return ColorTranslator.FromHtml(ProfileColorPalette.GetDefaultColor(fallbackService));
        }
    }
}
