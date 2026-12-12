using ACadSharp.Entities;
using ACadSharp.IO;
using ACadSharp.Objects;
using ACadSharp.Tables;
using ACadSharp.XData;
using CSMath;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;

namespace ACadSharp.Tests.IO.DXF;

public class DxfEntitySectionTests
{
	private static CadDocument roundtrip(CadDocument doc, out string text)
	{
		MemoryStream stream = new MemoryStream();
		DxfWriter.Write(stream, doc, false, new DxfWriterConfiguration { WriteShapes = true });
		byte[] bytes = stream.ToArray();
		text = Encoding.ASCII.GetString(bytes);
		return DxfReader.Read(new MemoryStream(bytes));
	}

	private static List<string> groups(string text)
	{
		return text.Replace("\r\n", "\n").Split('\n').Select(l => l.Trim()).ToList();
	}

	/// <summary>Index of the value line of a subclass marker (100), not of the same name in the CLASSES section.</summary>
	private static int subclass(List<string> lines, string marker)
	{
		for (int i = 1; i < lines.Count; i++)
		{
			if (lines[i] == marker && lines[i - 1] == "100")
			{
				return i;
			}
		}

		return -1;
	}

	[Theory]
	[InlineData(ACadVersion.AC1018)]
	[InlineData(ACadVersion.AC1032)]
	public void HatchStyleSeedPointsAndGradientColor(ACadVersion version)
	{
		CadDocument doc = new CadDocument(version);
		Hatch hatch = new Hatch();
		hatch.Style = HatchStyleType.Outer;
		hatch.Elevation = 2.5;
		hatch.SeedPoints.Add(new XY(1, 1));
		hatch.SeedPoints.Add(new XY(3, 4));
		Hatch.BoundaryPath path = new Hatch.BoundaryPath();
		path.Edges.Add(new Hatch.BoundaryPath.Polyline(
			new List<XYZ> { new XYZ(0, 0, 0), new XYZ(5, 0, 0), new XYZ(5, 5, 0), new XYZ(0, 5, 0) }));
		hatch.Paths.Add(path);
		hatch.GradientColor.Enabled = true;
		hatch.GradientColor.Name = "LINEAR";
		hatch.GradientColor.Colors.Add(new GradientColor { Value = 0, Color = new Color(10, 20, 30) });
		hatch.GradientColor.Colors.Add(new GradientColor { Value = 1, Color = new Color(200, 150, 100) });
		doc.Entities.Add(hatch);

		CadDocument result = roundtrip(doc, out _);
		Hatch read = result.GetCadObject<Hatch>(hatch.Handle);

		Assert.Equal(HatchStyleType.Outer, read.Style);
		Assert.Equal(hatch.SeedPoints, read.SeedPoints);
		Assert.Equal(2.5, read.Elevation);
		Assert.Equal(new Color(10, 20, 30), read.GradientColor.Colors[0].Color);
		Assert.Equal(new Color(200, 150, 100), read.GradientColor.Colors[1].Color);
	}

	[Fact]
	public void LineTypeShapeSegmentKeepsItsStyle()
	{
		CadDocument doc = new CadDocument(ACadVersion.AC1032);
		TextStyle shapes = new TextStyle("SHAPE_FILE") { Filename = "ltypeshp.shx" };
		shapes.Flags |= StyleFlags.IsShape;
		doc.TextStyles.Add(shapes);

		LineType lineType = new LineType("WITH_SHAPE");
		lineType.AddSegment(new LineType.Segment { Length = 0.5 });
		lineType.AddSegment(new LineType.Segment
		{
			Length = -0.2,
			Flags = LineTypeShapeFlags.Shape,
			ShapeNumber = 132,
			Style = shapes,
			Scale = 0.1,
		});
		doc.LineTypes.Add(lineType);

		CadDocument result = roundtrip(doc, out _);
		LineType read = result.LineTypes["WITH_SHAPE"];
		LineType.Segment segment = read.Segments.Single(s => s.Flags.HasFlag(LineTypeShapeFlags.Shape));

		//Shape file styles have no name in DXF (as AutoCAD writes them): the file identifies the style
		Assert.NotNull(segment.Style);
		Assert.Equal("ltypeshp.shx", segment.Style.Filename);
		Assert.Equal(132, segment.ShapeNumber);
	}

	[Fact]
	public void ShapeNameIsGroupTwo()
	{
		CadDocument doc = new CadDocument(ACadVersion.AC1032);
		TextStyle shapes = new TextStyle("SHAPES") { Filename = "shapes.shx" };
		shapes.Flags |= StyleFlags.IsShape;
		doc.TextStyles.Add(shapes);
		Shape shape = new Shape(shapes) { ShapeName = "BOX", InsertionPoint = new XYZ(1, 2, 0), Size = 2 };
		doc.Entities.Add(shape);

		CadDocument result = roundtrip(doc, out string text);
		Shape read = result.GetCadObject<Shape>(shape.Handle);

		Assert.Equal("BOX", read.ShapeName);
		Assert.Equal("shapes.shx", read.ShapeStyle?.Filename);
		List<string> lines = groups(text);
		int start = subclass(lines, "AcDbShape");
		Assert.True(start > 0);
		//Group codes follow the marker value at every other line
		int two = -1;
		for (int i = start + 1; i + 1 < lines.Count && lines[i] != "0"; i += 2)
		{
			if (lines[i] == "2")
			{
				two = i;
				break;
			}
		}

		Assert.True(two > 0, "group 2 not written");
		Assert.Equal("BOX", lines[two + 1]);
	}

	[Theory]
	[InlineData(ACadVersion.AC1015)]
	[InlineData(ACadVersion.AC1032)]
	public void ExtendedDataLayerIsWrittenAsLayerName(ACadVersion version)
	{
		CadDocument doc = new CadDocument(version);
		Layer layer = new Layer("XDATA_LAYER");
		doc.Layers.Add(layer);
		Line line = new Line(XYZ.Zero, new XYZ(1, 1, 0));
		doc.Entities.Add(line);
		line.ExtendedData.Add("ACAD", new ExtendedData(new ExtendedDataRecord[]
		{
			new ExtendedDataString("TEST"),
			new ExtendedDataLayer(layer.Handle),
		}));

		CadDocument result = roundtrip(doc, out string text);
		List<string> lines = groups(text);
		int code = lines.IndexOf("1003");
		Assert.True(code > 0, "1003 not written");
		Assert.Equal("XDATA_LAYER", lines[code + 1]);

		Line read = result.GetCadObject<Line>(line.Handle);
		ExtendedDataLayer record = read.ExtendedData.Get("ACAD").Records.OfType<ExtendedDataLayer>().Single();
		Assert.Equal("XDATA_LAYER", record.ResolveReference(result).Name);
	}

	[Fact]
	public void GeoDataKeepsLongDefinitionAndHostBlock()
	{
		CadDocument doc = new CadDocument(ACadVersion.AC1032);
		string definition = "<?xml version=\"1.0\" encoding=\"UTF-16\" standalone=\"no\" ?>"
			+ string.Concat(Enumerable.Range(0, 40).Select(i => $"<Parameter{i}>{i * 1.5}</Parameter{i}>"));
		GeoData geo = new GeoData
		{
			HostBlock = doc.ModelSpace,
			CoordinateSystemDefinition = definition,
			DesignPoint = new XYZ(1, 2, 0),
			ReferencePoint = new XYZ(30, 40, 0),
		};
		doc.RootDictionary.Add("ACAD_GEOGRAPHICDATA", geo);

		CadDocument result = roundtrip(doc, out _);
		Assert.True(result.RootDictionary.TryGetEntry("ACAD_GEOGRAPHICDATA", out GeoData read));
		Assert.Equal(definition, read.CoordinateSystemDefinition);
		Assert.Equal(result.ModelSpace.Handle, read.HostBlock?.Handle);
	}

	[Fact]
	public void R12DxfWithoutCodePageIsReadAsAnsi1252()
	{
		string dxf = "0\nSECTION\n2\nHEADER\n9\n$ACADVER\n1\nAC1009\n0\nENDSEC\n"
			+ "0\nSECTION\n2\nENTITIES\n0\nTEXT\n8\n0\n10\n0.0\n20\n0.0\n30\n0.0\n40\n1.0\n1\nØ 50\n0\nENDSEC\n0\nEOF\n";
		Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
		byte[] bytes = Encoding.GetEncoding(1252).GetBytes(dxf);

		CadDocument doc = DxfReader.Read(new MemoryStream(bytes));

		Assert.Equal("Ø 50", doc.Entities.OfType<TextEntity>().Single().Value);
	}

	[Theory]
	[InlineData(ACadVersion.AC1018, false)]
	[InlineData(ACadVersion.AC1021, false)]
	[InlineData(ACadVersion.AC1024, true)]
	[InlineData(ACadVersion.AC1032, true)]
	public void MultiLeaderVersionCodeOnlyFromR2010(ACadVersion version, bool expected)
	{
		CadDocument doc = new CadDocument(version);
		MultiLeader leader = new MultiLeader();
		doc.Entities.Add(leader);

		roundtrip(doc, out string text);
		List<string> lines = groups(text);
		int marker = subclass(lines, "AcDbMLeader");
		Assert.True(marker > 0);
		Assert.Equal(expected, lines[marker + 1] == "270");
	}
}
