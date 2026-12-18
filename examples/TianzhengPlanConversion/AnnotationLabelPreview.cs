#if TANGENT_LABEL_PREVIEW
using ACadSharp;
using ACadSharp.Entities;
using ACadSharp.Entities.Tangent;
using ACadSharp.Tables;
using System.Text.Json;
using System.Globalization;

internal sealed class AnnotationLabelPreview
{
    private readonly IReadOnlyDictionary<int, TchGlyphMeasure> _glyphs;

    private readonly Dictionary<string, Dictionary<int, double[]>> _shx;

    public AnnotationLabelPreview(string path, string shxPath)
    {
        _shx = shxPath is null ? new() : JsonSerializer.Deserialize<Dictionary<string, Dictionary<int, double[]>>>(File.ReadAllText(shxPath));
        var metrics = JsonSerializer.Deserialize<Dictionary<int, int[]>>(File.ReadAllText(path));
        _glyphs = metrics.ToDictionary(pair => pair.Key, pair =>
        {
            var values = pair.Value;
            return values.Length == 1
                ? new TchGlyphMeasure(values[0], null, null, null, null)
                : new TchGlyphMeasure(values[0], values[1], values[2], values[3], values[4]);
        });
    }

    public IReadOnlyList<Entity> ReadLabels(Entity entity, CadDocument document)
    {
        if (entity is not TchEntity tangent || tangent.PlanAnnotation is null)
            return [];

        var style = GetCaptionStyle(tangent, document);
        if (style is null)
            return [];
        if (style.Name == "_TCH_DIM")
            return TchSongTiLabelLayout.Create(tangent, style, GetSongTiGlyph);

        var annotation = tangent.PlanAnnotation;
        if (annotation.StoredLandingWidth is not double landing)
            return [];
        var results = new List<Entity>();
        double height = annotation.DrawingScale * annotation.NominalTextHeight;
        string[] rows = [annotation.UpperText, annotation.LowerText];
        for (int i = 0; i < rows.Length; i++)
        {
            if (rows[i].Length == 0)
                continue;
            var text = CreateShxCaption(tangent, style, rows[i], height, annotation.Elbow.X,
                annotation.Elbow.Y, landing, i == 0);
            if (text is null)
                return [];
            results.Add(text);
        }
        return results;
    }

    public bool AddIndexLabels(TchEntity source, TchIndexPointerData data, CadDocument document, List<Entity> parts)
    {
        var style = GetCaptionStyle(source, document);
        if (!document.TextStyles.TryGetValue("_TCH_LABEL", out var labelStyle)
            || !_shx.ContainsKey("COMPLEX"))
            return false;

        bool complete = true;
        for (int i = 0; i < data.Labels.Count; i++)
        {
            var center = data.GetLabelCenter(i);
            var row = data.Labels[i];
            foreach (var (value, upper) in new[] { (row.Upper, true), (row.Lower, false) })
            {
                if (value.Length == 0)
                    continue;
                if (GetStrokeWidth("COMPLEX", value) is not double rawWidth || rawWidth <= 0)
                {
                    complete = false;
                    continue;
                }
                double widthFactor = value == "-" ? (2.0 / 3) / rawWidth : 1;
                double halfWidth = rawWidth * widthFactor / 2;
                double height = 0.6 * data.Radius / Math.Sqrt(halfWidth * halfWidth + 1.21);
                double xOffset = height * halfWidth;
                double cap = Math.Sqrt(data.Radius * data.Radius - xOffset * xOffset);
                double yOffset = upper ? 0.4 * (cap - height) : -0.4 * cap - 0.6 * height;
                parts.Add(CreateText(source, labelStyle, value, height, widthFactor,
                    center.X - xOffset, center.Y + yOffset));
            }
        }

        if (data.Caption.Length == 0)
            return complete;
        if (style is null)
            return false;
        if (style.Name == "_TCH_DIM")
        {
            var songTi = TchSongTiLabelLayout.CreateIndexCaption(source, data, style, GetSongTiGlyph);
            parts.AddRange(songTi);
            return complete && songTi.Count > 0;
        }
        var shx = CreateShxCaption(source, style, data.Caption, data.CaptionHeight, data.Elbow.X,
            data.Elbow.Y, data.LandingWidth, true);
        if (shx is null)
            return false;
        parts.Add(shx);
        return complete;
    }

    public IReadOnlyList<Entity> ReadElevation(TchElevation source, CadDocument document)
    {
        var style = GetCaptionStyle(source, document);
        if (style is null || source.NativeMarker is not { } marker)
            return [];
        var shape = source.CreateNativeShape().ToList();
        TextEntity text;
        if (style.Name == "_TCH_DIM")
        {
            text = TchSongTiLabelLayout.CreateElevationLabel(source, style, GetSongTiGlyph);
        }
        else
        {
            if (!IsRomansHztxt(style) || GetStrokeWidth("ROMANS", source.Level) is not double width)
                return [];
            double x = source.Position.X + marker.TextShift - 0.4 * width * marker.Height * style.Width - 0.3 * marker.Scale;
            text = CreateText(source, style, source.Level, marker.Height, style.Width, x, source.Position.Y + marker.Rise);
        }
        if (text is null)
            return [];
        shape.Add(text);
        return shape;
    }

    public IReadOnlyList<Entity> ReadStandaloneText(TchText source, CadDocument document)
    {
        if (!source.HasNativeTextFields)
            return [];

        if (source.ObjectName == "TCH_MTEXT")
            return document.TextStyles.TryGetValue("Standard", out var standard) ?
                [CreateText(source, standard, source.Value, source.Height, standard.Width,
                    source.InsertionPoint.X, source.InsertionPoint.Y)] : [];

        var style = GetCaptionStyle(source, document);
        if (style is null)
            return [];
        if (source.DrawingTitle is { } title)
            return ReadTitle(source, document, style, title.ScaleText, title.ScaleHeight, title.StrokeWidth, title.ShowScale);
        if (style.Name == "_TCH_DIM")
            return TchSongTiLabelLayout.CreateRightAligned(source, style, GetSongTiGlyph);
        if (!IsRomansHztxt(style) || GetStrokeWidth("ROMANS", source.Value) is not double width)
            return [];

        return [CreateText(source, style, source.Value, source.Height, style.Width,
            source.InsertionPoint.X - width * source.Height * style.Width, source.InsertionPoint.Y)];
    }

    private IReadOnlyList<Entity> ReadTitle(TchText source, CadDocument document, TextStyle style,
        string scaleText, double scaleHeight, double strokeWidth, bool showScale)
    {
        if (!IsRomansHztxt(style) || !_shx.TryGetValue("ROMANS", out var glyphs))
            return [];

        string value = source.Value;
        string number = null;
        if (value.StartsWith("^C", StringComparison.Ordinal))
        {
            int delimiter = value.IndexOf("^C", 2, StringComparison.Ordinal);
            if (delimiter < 2)
                return [];
            number = value.Substring(2, delimiter - 2);
            value = value.Substring(delimiter + 2);
            if (number != "1")
                return [];
        }
        string label = value.TrimEnd();
        if (GetStrokeWidth("ROMANS", label) is not double inkWidth)
            return [];
        if (label.Length < value.Length)
            inkWidth = label.Sum(ch => glyphs[ch][0]);

        double height = source.Height;
        double titleWidth = inkWidth * height * style.Width;
        double width = titleWidth + (number is null ? 0 : height)
            + (showScale ? scaleHeight + 0.2 : 0.2 * height);
        double y = source.InsertionPoint.Y;
        double left = source.InsertionPoint.X - width / 2;
        double right = left + width;
        double labelX = left;
        var output = new List<Entity>();
        if (number is not null)
        {
            double centerX = left + 0.5 * height;
            double centerY = y + 0.4 * height;
            var circle = new Circle { Center = new CSMath.XYZ(centerX, centerY, 0), Radius = height * 0.45 };
            circle.MatchProperties(source);
            circle.Color = new Color(7);
            output.Add(circle);
            double numberHeight = height * (3.735529411764706 / 7);
            double numberWidth = style.Width / 4;
            output.Add(CreateText(source, style, number, numberHeight, numberWidth,
                centerX - numberHeight * numberWidth * (10.0 / 21), centerY - numberHeight / 2));
            labelX += height;
        }
        output.Add(CreateText(source, style, label, height, style.Width, labelX, y));
        if (showScale)
        {
            if (!document.TextStyles.TryGetValue("Standard", out var standard))
                return [];
            output.Add(CreateText(source, standard, scaleText, scaleHeight, standard.Width,
                right - 0.2 * scaleHeight, y));
        }

        double minY = label.Select(ch => glyphs.TryGetValue(ch, out var metric) && metric.Length >= 4 ? metric[3] : 0).Min();
        double firstY = y - (showScale ? 0.25 : 0.2 - minY) * height;
        output.Add(TitleLine(source, left, right, firstY, strokeWidth));
        output.Add(TitleLine(source, left, right, firstY - 0.2 * height, 0));
        return output;
    }

    private static LwPolyline TitleLine(TchEntity source, double left, double right, double y, double width)
    {
        var line = new LwPolyline();
        line.MatchProperties(source);
        line.Vertices.Add(new LwPolyline.Vertex(left, y) { StartWidth = width, EndWidth = width });
        line.Vertices.Add(new LwPolyline.Vertex(right, y) { StartWidth = width, EndWidth = width });
        return line;
    }

    private static bool IsRomansHztxt(TextStyle style) =>
        string.Equals(Path.GetFileNameWithoutExtension(style.Filename), "ROMANS", StringComparison.OrdinalIgnoreCase)
        && string.Equals(Path.GetFileNameWithoutExtension(style.BigFontFilename), "HZTXT", StringComparison.OrdinalIgnoreCase);

    private TchGlyphMeasure GetSongTiGlyph(char ch) => _glyphs.TryGetValue(ch, out var glyph) ? glyph : null;

    private static TextStyle GetCaptionStyle(TchEntity source, CadDocument document)
    {
        var styles = source.ClassHandles.Select(handle =>
            document.TryGetCadObject<TextStyle>(handle, out var style) ? style : null)
            .Where(style => style is not null && style.Name != "_TCH_LABEL" && style.Name != "Standard").Distinct().ToArray();
        return styles.Length == 1 ? styles[0] : null;
    }

    private double? GetStrokeWidth(string font, string value)
    {
        if (!_shx.TryGetValue(font, out var glyphs))
            return null;

        double advance = 0, min = double.PositiveInfinity, max = double.NegativeInfinity;
        foreach (char ch in value)
        {
            if (!glyphs.TryGetValue(ch, out var glyph))
                return null;
            if (glyph.Length >= 3)
            {
                min = Math.Min(min, advance + glyph[1]);
                max = Math.Max(max, advance + glyph[2]);
            }
            advance += glyph[0];
        }
        return double.IsFinite(min) ? max - min : null;
    }

    private TextEntity CreateShxCaption(TchEntity source, TextStyle style, string value,
        double height, double elbowX, double elbowY, double landing, bool upper)
    {
        if (!IsRomansHztxt(style)
            || GetStrokeWidth("ROMANS", value) is not double strokeWidth
            || !double.IsFinite(height) || height <= 0)
            return null;

        double x = elbowX + landing + (landing > 0 ? -0.3 * height - strokeWidth * style.Width * height : 0.3 * height);
        double y = elbowY + (upper ? 0.3 * height : -1.3 * height);
        return CreateText(source, style, value, height, style.Width, x, y);
    }

    private static TextEntity CreateText(TchEntity source, TextStyle style, string value, double height,
        double widthFactor, double x, double y)
    {
        var text = new TextEntity
        {
            Value = value,
            InsertPoint = new CSMath.XYZ(x, y, 0),
            Height = height,
            WidthFactor = widthFactor
        };
        text.MatchProperties(source);
        text.Style = style;
        text.Color = new Color(7);
        return text;
    }

    public static bool ApplyDimensionStyle(Entity source, Entity[] replacements, CadDocument document)
    {
        if (source is not TchDimension2 { NativeDrawingScale: double scale } tangent)
            return true;

        DimensionStyle[] styles = tangent.ClassHandles.Select(handle =>
            document.TryGetCadObject<DimensionStyle>(handle, out var style) ? style : null)
            .Where(style => style is not null).Distinct().ToArray();
        if (styles.Length != 1)
            return false;

        var basis = styles[0];
        string name = basis.Name + "&&" + scale.ToString("G17", CultureInfo.InvariantCulture);
        if (!document.DimensionStyles.TryGetValue(name, out var scaled))
        {
            scaled = (DimensionStyle)basis.Clone();
            scaled.Name = name;
            scaled.ScaleFactor = 1;
            scaled.ArrowSize *= scale;
            scaled.DimensionLineGap *= scale;
            scaled.DimensionLineExtension *= scale;
            scaled.DimensionLineIncrement *= scale;
            scaled.ExtensionLineExtension *= scale;
            scaled.ExtensionLineOffset *= scale;
            scaled.FixedExtensionLineLength *= scale;
            scaled.TextHeight *= scale;
            scaled.TickSize *= scale;
            var text = basis.Style;
            if (text is not null)
            {
                string textName = text.Name.ToUpperInvariant() + "_T3";
                if (!document.TextStyles.TryGetValue(textName, out var textStyle))
                {
                    textStyle = (TextStyle)text.Clone();
                    textStyle.Name = textName;
                    document.TextStyles.Add(textStyle);
                }
                scaled.Style = textStyle;
            }
            document.DimensionStyles.Add(scaled);
        }

        foreach (var dimension in replacements.OfType<Dimension>())
            dimension.Style = scaled;
        return true;
    }
}
#endif
