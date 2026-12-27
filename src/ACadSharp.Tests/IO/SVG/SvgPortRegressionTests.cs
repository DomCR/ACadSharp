using ACadSharp.Entities;
using ACadSharp.IO;
using ACadSharp.IO.SVG;
using ACadSharp.Tables;
using CSMath;
using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Xunit;

namespace ACadSharp.Tests.IO.SVG;

public class SvgPortRegressionTests
{
	private static XDocument write(CadDocument document, SvgConfiguration configuration = null)
	{
		using var stream = new MemoryStream();
		using var writer = new SvgXmlWriter(stream, configuration ?? new SvgConfiguration());
		writer.WriteBlock(document.ModelSpace);
		return XDocument.Load(new MemoryStream(stream.ToArray()));
	}

	[Fact]
	public void HiddenEntitiesDoNotExpandTheViewBox()
	{
		var document = new CadDocument();
		document.Entities.Add(new Line(new XYZ(1, 2, 0), new XYZ(11, 12, 0)));
		document.Entities.Add(new Line(new XYZ(-1000, -1000, 0), new XYZ(1000, 1000, 0)) { IsInvisible = true });
		var svg = write(document);
		Assert.Single(svg.Descendants(), e => e.Name.LocalName == "line");
		Assert.Equal("1 2 10 10", svg.Root.Attribute("viewBox").Value);
	}

	[Fact]
	public void NestedByBlockColorsAndHandlesFollowInsertionPaths()
	{
		var document = new CadDocument();
		var block = new BlockRecord("CHILD"); document.BlockRecords.Add(block);
		var line = new Line(XYZ.Zero, XYZ.AxisX) { Color = Color.ByBlock }; block.Entities.Add(line);
		var insert = new Insert(block) { Color = new Color(1) }; document.Entities.Add(insert);
		var svg = write(document, new SvgConfiguration { WriteObjectIds = true });
		var actual = Assert.Single(svg.Descendants(), e => e.Name.LocalName == "line");
		Assert.Equal("rgb(255,0,0)", actual.Attribute("stroke").Value);
		Assert.Equal(line.Handle.ToString("X"), actual.Parent.Attribute("data-handle").Value);
		Assert.Equal(insert.Handle.ToString("X"), actual.Parent.Attribute("data-block-path").Value);
		Assert.DoesNotContain(write(document).Descendants(), e => e.Attribute("data-handle") != null);
	}

	[Fact]
	public void AdaptiveColorsFontsAndLeaderGeometryAreWritten()
	{
		var document = new CadDocument();
		var style = new TextStyle("SVG_FONT") { Filename = "arial.ttf", TrueType = FontFlags.Bold | FontFlags.Italic };
		document.TextStyles.Add(style);
		document.Entities.Add(new TextEntity { Value = "Text", Style = style, Color = Color.Default });
		var leader = new Leader { ArrowHeadEnabled = true };
		leader.Vertices.Add(XYZ.Zero); leader.Vertices.Add(new XYZ(5, 5, 0)); document.Entities.Add(leader);
		var svg = write(document, new SvgConfiguration { BackgroundColor = new Color(255, 255, 255) });
		var text = Assert.Single(svg.Descendants(), e => e.Name.LocalName == "text");
		Assert.Equal("rgb(0,0,0)", text.Attribute("fill").Value);
		Assert.Equal("bold", text.Attribute("font-weight").Value); Assert.Equal("italic", text.Attribute("font-style").Value);
		Assert.Contains(svg.Descendants(), e => e.Name.LocalName == "polyline");
		Assert.Contains(svg.Descendants(), e => e.Name.LocalName == "polygon");
	}

	[Fact]
	public void CircleCoordinatesAreTransformedOnceAndArcSweepWraps()
	{
		var document = new CadDocument();
		var block = new BlockRecord("CIRCLE"); document.BlockRecords.Add(block);
		block.Entities.Add(new Circle { Center = new XYZ(2, 3, 0), Radius = 1 });
		document.Entities.Add(new Insert(block) { InsertPoint = new XYZ(10, 20, 0) });
		document.Entities.Add(new Arc { Radius = 2, StartAngle = 5 * Math.PI / 3, EndAngle = Math.PI / 3 });
		var svg = write(document);
		var circle = Assert.Single(svg.Descendants(), e => e.Name.LocalName == "circle");
		Assert.Equal("2", circle.Attribute("cx").Value); Assert.Equal("3", circle.Attribute("cy").Value);
		Assert.Contains("10,20", circle.Parent.Attribute("transform").Value);
		var arc = Assert.Single(svg.Descendants(), e => e.Name.LocalName == "path");
		Assert.Contains("0 0 1", arc.Attribute("d").Value);
	}
}
