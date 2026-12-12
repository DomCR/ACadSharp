using ACadSharp;
using ACadSharp.Entities;
using ACadSharp.IO;
using System.Text.Json;

if (args.Length != 3 || args[0] != "--convert")
{
    Console.Error.WriteLine("Usage: TianzhengPlanConversion --convert source.dwg output.dwg");
    return 1;
}
return WritePreview(args[1], args[2], includeLeaderLines: true, requireComplete: true);

static string[] Viewports(CadDocument drawing) => drawing.BlockRecords
    .Where(block => block.Layout is not null)
    .SelectMany(block => block.Entities.OfType<Viewport>().Select(viewport =>
        JsonSerializer.Serialize(new { Layout = block.Layout.Name, viewport.Handle, viewport.Center,
            viewport.Width, viewport.Height, viewport.ViewCenter, viewport.ViewTarget, viewport.ViewDirection, viewport.ViewHeight,
            viewport.TwistAngle, viewport.Status, viewport.ActiveStatus, ClipHandle = viewport.Boundary?.Handle,
            FrozenLayers = viewport.FrozenLayers.Select(layer => layer.Name).Order(StringComparer.Ordinal) })))
    .Order(StringComparer.Ordinal).ToArray();




static int WritePreview(string source, string output, bool includeLeaderLines, bool requireComplete = false)
{
    string reportPath = Path.ChangeExtension(output, ".json");
    if (File.Exists(output) || File.Exists(reportPath))
        throw new IOException("The preview output or report already exists.");

    var warnings = new Dictionary<string, int>();
    void Record(object sender, NotificationEventArgs e)
    {
        if (warnings.TryGetValue(e.Message, out int count))
            warnings[e.Message] = count + 1;
        else
            warnings[e.Message] = 1;
    }

    var config = new DwgReaderConfiguration
    {
        KeepUnknownEntities = true,
        KeepUnknownNonGraphicalObjects = true
    };
    var drawing = DwgReader.Read(source, config);
    var before = Viewports(drawing);
    var baseline = drawing.BlockRecords.SelectMany(block => block.Entities.Where(e => !e.ObjectName.StartsWith("TCH_", StringComparison.OrdinalIgnoreCase)).Select(entity => (entity.Handle, Block: block.Name, Type: entity.ObjectName))).ToArray();
    int sourceRegions = drawing.BlockRecords.Sum(block => block.Entities.Count(entity => entity is Region));
#if TANGENT_LABEL_PREVIEW
    var metricPath = Environment.GetEnvironmentVariable("TANGENT_SONGTI_METRICS");
    var shxPath = Environment.GetEnvironmentVariable("TANGENT_SHX_METRICS");
    if (requireComplete && (metricPath is null || shxPath is null))
        throw new InvalidOperationException("Load both the SongTi and SHX font metrics before converting.");
    var labelPreview = metricPath is null ? null : new AnnotationLabelPreview(metricPath, shxPath);
#endif
    var outcomes = new List<object>();
    int converted = 0;
    int partial = 0;
    var generatedLines = new List<(string SourceHandle, Entity Entity)>();
    foreach (var block in drawing.BlockRecords.ToArray())
    {
        foreach (var entity in block.Entities.Where(entity =>
            entity.ObjectName.StartsWith("TCH_", StringComparison.OrdinalIgnoreCase)).ToArray())
        {
            string name = entity.ObjectName;
            string handle = entity.Handle.ToString("X");
            Entity[] replacement = [];
            string error = null;
            try
            {
                var method = entity.GetType().GetMethod("ToStandardEntities", Type.EmptyTypes);
                if (method is not null)
                    replacement = ((IEnumerable<Entity>)method.Invoke(entity, null)).ToArray();
            }
            catch (Exception e)
            {
                error = (e.InnerException ?? e).Message;
            }
            bool isPartial = false;
#if TANGENT_LABEL_PREVIEW
            if (includeLeaderLines && entity is ACadSharp.Entities.Tangent.TchElevation elevation)
                replacement = labelPreview is null ? [] : labelPreview.ReadElevation(elevation, drawing).ToArray();
            if (includeLeaderLines && entity is ACadSharp.Entities.Tangent.TchText text)
                replacement = labelPreview is null ? [] : labelPreview.ReadStandaloneText(text, drawing).ToArray();
            if (includeLeaderLines && name == "TCH_INDEXPOINTER" && entity is ACadSharp.Entities.Tangent.TchEntity tangent)
            {
                replacement = [];
                if (ACadSharp.Entities.Tangent.TchIndexPointerData.Read(tangent) is { } index)
                {
                    var parts = index.CreateGeometry(tangent).ToList();
                    isPartial = labelPreview is null || !labelPreview.AddIndexLabels(tangent, index, drawing, parts);
                    replacement = parts.ToArray();
                }
            }
            if (requireComplete && entity is ACadSharp.Entities.Tangent.TchDimension2 { NativeDrawingScale: null })
                replacement = [];
#endif
            if (replacement.Length == 0 && includeLeaderLines)
            {
                replacement = CreateVerifiedLeaderParts(entity);
                isPartial = replacement.Length > 0;
#if TANGENT_LABEL_PREVIEW
                if (isPartial && labelPreview is not null)
                {
                    var labels = labelPreview.ReadLabels(entity, drawing);
                    if (labels.Count > 0)
                    {
                        replacement = replacement.Concat(labels).ToArray();
                        isPartial = false;
                    }
                }
#endif
            }
#if TANGENT_LABEL_PREVIEW
            if (replacement.Length > 0 && !AnnotationLabelPreview.ApplyDimensionStyle(entity, replacement, drawing))
                isPartial = true;
#endif
            if (requireComplete && name is not ("TCH_TEXT" or "TCH_MTEXT" or "TCH_DRAWINGNAME"
                or "TCH_INDEXPOINTER" or "TCH_COORD" or "TCH_MULTILEADER" or "TCH_ELEVATION" or "TCH_DIMENSION2"))
                isPartial = true;
            foreach (var part in replacement)
            {
                if (name == "TCH_COORD" && part is Line)
                    part.Color = ACadSharp.Color.Green;
                if (name == "TCH_MTEXT")
                    part.Color = ACadSharp.Color.ByLayer;
                if (name == "TCH_TEXT")
                    part.LineType = ACadSharp.Tables.LineType.ByBlock;
            }
            if (replacement.Length > 0)
            {
                block.Entities.AddRange(replacement);
                block.Entities.Remove(entity);
                if (isPartial)
                {
                    partial++;
                    generatedLines.AddRange(replacement.Select(part => (handle, part)));
                }
                else
                {
                    converted++;
                    generatedLines.AddRange(replacement.Select(part => (handle, part)));
                }
            }
            outcomes.Add(new { Handle = handle, Class = name, StandardEntities = replacement.Length, Partial = isPartial, Error = error });
        }
    }

    if (requireComplete && (converted != outcomes.Count || partial != 0))
    {
        File.WriteAllText(reportPath, JsonSerializer.Serialize(new { Status = "incomplete", Outcomes = outcomes },
            new JsonSerializerOptions { WriteIndented = true }));
        return 2;
    }

    string temporary = requireComplete
        ? Path.Combine(Path.GetDirectoryName(Path.GetFullPath(output)), Guid.NewGuid() + ".pending.dwg")
        : output;
    DwgWriter.Write(temporary, drawing, notification: Record);
    var reopened = DwgReader.Read(temporary, config);
    var reopenedEntities = reopened.BlockRecords.SelectMany(b => b.Entities).ToArray();
    int remainingTch = reopenedEntities.Count(e => e.ObjectName.StartsWith("TCH_", StringComparison.OrdinalIgnoreCase));
    var reopenedByHandle = reopenedEntities.ToDictionary(entity => entity.Handle);
    var after = reopened.BlockRecords.SelectMany(block => block.Entities.Select(entity => (entity.Handle, Block: block.Name, Type: entity.ObjectName))).ToHashSet();
    File.WriteAllText(reportPath, JsonSerializer.Serialize(new
    {
        PreviewOnly = !requireComplete,
        Source = Path.GetFileName(source),
        ConvertedSourceEntities = converted,
        PartialSourceEntities = partial,
        OmittedSourceEntities = outcomes.Count - converted - partial,
        GeneratedLines = generatedLines.Select(item => new
        {
            item.SourceHandle,
            Handle = item.Entity.Handle.ToString("X"),
            ColorIndex = reopenedByHandle.TryGetValue(item.Entity.Handle, out var replacement) ? replacement.Color.Index : (short?)null,
            LineType = replacement?.LineType?.Name,
            Reopened = reopenedByHandle.TryGetValue(item.Entity.Handle, out var entity) ? ReportPrimitive(entity) : null
        }),
        ReopenedTangentEntities = remainingTch,
        SourceRegions = sourceRegions,
        OrdinarySourceEntities = baseline.Length,
        OrdinaryMissingOrChanged = baseline.Where(entry => !after.Contains(entry)).GroupBy(entry => entry.Type).ToDictionary(group => group.Key, group => group.Count()),
        ReopenedRegions = reopenedEntities.Count(entity => entity is Region),
        DimensionStyles = drawing.DimensionStyles.Select(style => style.Name).ToArray(),
        TextStyles = drawing.TextStyles.Select(style => new { style.Name, style.Filename, style.BigFontFilename }).ToArray(),
        ReopenedViewportCount = Viewports(reopened).Length,
        ViewportStates = Viewports(reopened).Select(value => JsonDocument.Parse(value)).Select(value => value.RootElement.Clone()),
        ViewportsEqual = before.SequenceEqual(Viewports(reopened)),
        Outcomes = outcomes,
        WriterWarnings = warnings.OrderByDescending(item => item.Value).Take(30).ToDictionary()
    }, new JsonSerializerOptions { WriteIndented = true }));
    bool verified = remainingTch == 0 && before.SequenceEqual(Viewports(reopened))
        && baseline.All(after.Contains) && generatedLines.All(part => reopenedByHandle.ContainsKey(part.Entity.Handle));
    if (requireComplete)
    {
        if (!verified || warnings.Count > 0)
            return 2;
        File.Move(temporary, output);
    }
    return verified ? 0 : 2;
}







static Entity[] CreateVerifiedLeaderParts(Entity entity)
{
    var annotation = entity.GetType().GetProperty("PlanAnnotation")?.GetValue(entity);
    if (annotation is null)
        return [];
    var type = annotation.GetType();
    var parts = ((IEnumerable<Line>)type.GetMethod("CreateLeaderLines").Invoke(annotation, [entity])).Cast<Entity>().ToList();
    var landing = (Line)type.GetMethod("CreateStoredLanding").Invoke(annotation, [entity]);
    if (landing is not null)
        parts.Add(landing);
    parts.AddRange((IEnumerable<LwPolyline>)type.GetMethod("CreateDotMarkers").Invoke(annotation, [entity]));
    return parts.ToArray();
}



static object ReportPrimitive(Entity entity) => entity switch
{
    Hatch hatch => new { Type = "HATCH", hatch.IsSolid, Loops = hatch.Paths.Select(path => path.Edges.OfType<Hatch.BoundaryPath.Polyline>().SelectMany(polyline => polyline.Vertices)), Layer = hatch.Layer.Name },
    Circle circle => new { Type = "Circle", circle.Center, circle.Radius, Layer = circle.Layer.Name },
    Line line => new { Type = "Line", line.StartPoint, line.EndPoint, Layer = line.Layer.Name },
    DimensionAligned dimension => new { Type = "AlignedDimension", dimension.FirstPoint, dimension.SecondPoint, dimension.DefinitionPoint, dimension.TextMiddlePoint, dimension.IsTextUserDefinedLocation, Layer = dimension.Layer.Name, Style = dimension.Style.Name, dimension.Style.TextHeight, dimension.Style.ArrowSize, dimension.Style.DimensionLineGap, dimension.Style.ExtensionLineOffset, dimension.Style.ExtensionLineExtension, dimension.Style.LinearScaleFactor, TextStyle = dimension.Style.Style?.Name },
    TextEntity text => new { Type = "Text", text.Value, text.InsertPoint, text.Height, text.Rotation, text.WidthFactor, Style = text.Style.Name, Layer = text.Layer.Name },
    LwPolyline polyline => new
    {
        Type = "Polyline", Layer = polyline.Layer.Name, polyline.IsClosed,
        Vertices = polyline.Vertices.Select(vertex => new { vertex.Location, vertex.Bulge, vertex.StartWidth, vertex.EndWidth })
    },
    _ => null
};
