using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace MasterOfDifficulty;

// The four small pictures from the mockup's inline SVG, drawn with Painter2D. The points are
// in each icon's own view units (24x24, or 10x16 for the grip) and are mapped to the element.
internal static class Icons
{
    // The star path "m12 2.8 2.8 5.8 6.4.9-4.6 4.5 1.1 6.4L12 17.4l-5.7 3 1.1-6.4-4.6-4.5 6.4-.9Z"
    // from docs/mockup/index.html, worked out to absolute points (relative moves added up):
    // (12,2.8) (14.8,8.6) (21.2,9.5) (16.6,14) (17.7,20.4) (12,17.4) (6.3,20.4) (7.4,14) (2.8,9.5) (9.2,8.6)
    private static readonly Vector2[] StarPoints =
    {
        new(12f, 2.8f), new(14.8f, 8.6f), new(21.2f, 9.5f), new(16.6f, 14f), new(17.7f, 20.4f),
        new(12f, 17.4f), new(6.3f, 20.4f), new(7.4f, 14f), new(2.8f, 9.5f), new(9.2f, 8.6f),
    };

    // Six filled dots, radius 1.5, at x 2.5 and 7.5 and y 3, 8 and 13.
    private static readonly float[] GripColumns = { 2.5f, 7.5f };
    private static readonly float[] GripRows = { 3f, 8f, 13f };

    // Set by Icon just before its draw code runs (UI thread only): the element rectangle and the
    // scale from view units to pixels on each axis, and the one scale used for lengths.
    private static Rect _box;
    private static float _scaleX;
    private static float _scaleY;
    private static float _unit;

    public static VisualElement Star(bool filled) =>
        new Icon("Star", 24, 24, 18, 18, (p, c) => DrawStar(p, c, filled));

    public static VisualElement Pencil() =>
        new Icon("Pencil", 24, 24, 18, 18, (p, _) => DrawPencil(p));

    public static VisualElement Grip() =>
        new Icon("Grip", 10, 16, 10, 16, (p, _) => DrawGrip(p));

    public static VisualElement Bulb() =>
        new Icon("Bulb", 24, 24, 15, 15, (p, _) => DrawBulb(p));

    private static Vector2 At(float x, float y) => new(x * _scaleX + _box.x, y * _scaleY + _box.y);

    private static float Len(float viewLength) => viewLength * _unit;

    private static void DrawStar(Painter2D p, Color color, bool filled)
    {
        if (filled)
        {
            StarPath(p);
            p.fillColor = color;
            p.Fill();
        }
        StarPath(p);
        p.Stroke();
    }

    private static void StarPath(Painter2D p)
    {
        p.BeginPath();
        p.MoveTo(At(StarPoints[0].x, StarPoints[0].y));
        for (var i = 1; i < StarPoints.Length; i++)
        {
            p.LineTo(At(StarPoints[i].x, StarPoints[i].y));
        }
        p.ClosePath();
    }

    // Rename: the line "M12 20h9" and the pencil "M16.5 3.5a2.1 2.1 0 0 1 3 3L7 19l-4 1 1-4Z".
    // The tip arc is the half circle of radius 2.1213 about (18,5), from 225 to 405 degrees, so it
    // runs (16.5,3.5) to (19.5,6.5) through the apex (19.5,3.5).
    private static void DrawPencil(Painter2D p)
    {
        p.BeginPath();
        p.MoveTo(At(12f, 20f));
        p.LineTo(At(21f, 20f));
        p.Stroke();

        p.BeginPath();
        p.Arc(At(18f, 5f), Len(2.1213f), Angle.Degrees(225), Angle.Degrees(405));
        p.LineTo(At(7f, 19f));
        p.LineTo(At(3f, 20f));
        p.LineTo(At(4f, 16f));
        p.ClosePath();
        p.Stroke();
    }

    private static void DrawGrip(Painter2D p)
    {
        foreach (var y in GripRows)
        {
            foreach (var x in GripColumns)
            {
                p.BeginPath();
                p.Arc(At(x, y), Len(1.5f), Angle.Degrees(0), Angle.Degrees(360));
                p.Fill();
            }
        }
    }

    // The bulb outline: a circle of radius 7 around (12,9), open at the bottom, closed by the two
    // necks to the base (9,17)-(15,17). The necks are the SVG's curves, walked from the base up so
    // the arcs run clockwise from the left neck, over the top, to the right neck.
    private static void DrawBulb(Painter2D p)
    {
        p.BeginPath();
        p.MoveTo(At(9f, 18f));
        p.LineTo(At(15f, 18f));
        p.Stroke();

        p.BeginPath();
        p.MoveTo(At(10f, 22f));
        p.LineTo(At(14f, 22f));
        p.Stroke();

        p.BeginPath();
        p.MoveTo(At(9f, 17f));
        p.BezierCurveTo(At(9f, 16f), At(8.6f, 15.2f), At(8f, 14.7f));
        p.Arc(At(12f, 9f), Len(7f), Angle.Degrees(125), Angle.Degrees(270));
        p.Arc(At(12f, 9f), Len(7f), Angle.Degrees(270), Angle.Degrees(415));
        p.BezierCurveTo(At(15.4f, 15.2f), At(15f, 16f), At(15f, 17f));
        p.ClosePath();
        p.Stroke();
    }

    private sealed class Icon : VisualElement
    {
        private readonly float _viewWidth;
        private readonly float _viewHeight;
        private readonly Action<Painter2D, Color> _draw;

        public Icon(string name, float viewWidth, float viewHeight, float width, float height, Action<Painter2D, Color> draw)
        {
            this.name = name;
            _viewWidth = viewWidth;
            _viewHeight = viewHeight;
            _draw = draw;
            style.width = width;
            style.height = height;
            style.flexShrink = 0;
            pickingMode = PickingMode.Ignore;
            // UI Toolkit repaints when the inherited colour changes, so no style event handler is needed.
            generateVisualContent += context => ModLog.Guard("Drawing " + this.name, () => Paint(context), once: true);
        }

        private void Paint(MeshGenerationContext context)
        {
            var box = contentRect;
            if (!(box.width > 0 && box.height > 0))
            {
                return;
            }

            _box = box;
            _scaleX = box.width / _viewWidth;
            _scaleY = box.height / _viewHeight;
            _unit = box.width / _viewWidth;

            var painter = context.painter2D;
            var color = resolvedStyle.color;
            painter.strokeColor = color;
            painter.fillColor = color;
            painter.lineWidth = Len(2f);
            painter.lineCap = LineCap.Round;
            painter.lineJoin = LineJoin.Round;
            _draw(painter, color);
        }
    }
}
