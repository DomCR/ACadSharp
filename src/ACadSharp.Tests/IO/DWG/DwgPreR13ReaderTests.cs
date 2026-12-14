using ACadSharp.Entities;
using ACadSharp.IO;
using ACadSharp.Tables;
using ACadSharp.Tests.TestModels;
using CSMath;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace ACadSharp.Tests.IO.DWG;

public class DwgPreR13ReaderTests : CadReaderTestsBase<DwgReader>
{
	public static TheoryData<FileModel> PreR13DwgFilePaths { get; } = new();

	static DwgPreR13ReaderTests()
	{
		loadSamples("", "_AC1006", "dwg", PreR13DwgFilePaths);
		loadSamples("", "_AC1009", "dwg", PreR13DwgFilePaths);
	}

	public DwgPreR13ReaderTests(ITestOutputHelper output) : base(output)
	{
	}

	[Theory]
	[MemberData(nameof(PreR13DwgFilePaths))]
	public void AnonymousBlocks(FileModel test)
	{
		CadDocument doc = this.getDocument(test);

		//The drawing stores *D, the number is the index in the block table
		DimensionLinear dimension = doc.ModelSpace.Entities.OfType<DimensionLinear>().First();
		Assert.Equal("*D1", dimension.Block.Name);
		Assert.True(dimension.Block.IsAnonymous);

		//The block holds the geometry of the dimension
		Assert.Equal(3, dimension.Block.Entities.OfType<Line>().Count());
		Assert.Equal(2, dimension.Block.Entities.OfType<Solid>().Count());
		Assert.Equal(3, dimension.Block.Entities.OfType<Point>().Count(p => p.Layer.Name == "DEFPOINTS"));

		IEnumerable<string> names = doc.BlockRecords.Where(b => b.IsAnonymous).Select(b => b.Name);
		Assert.All(names, n => Assert.Matches(@"^\*[DTUX]\d+$", n));
	}

	[Theory]
	[MemberData(nameof(PreR13DwgFilePaths))]
	public void Arc(FileModel test)
	{
		Arc arc = this.getDocument(test).ModelSpace.Entities.OfType<Arc>().Single();

		Assert.Equal(56.351792, arc.Center.X, 6);
		Assert.Equal(4.697602, arc.Center.Y, 6);
		Assert.Equal(3.044494, arc.Radius, 6);
		Assert.Equal(MathHelper.DegToRad(341.043545), arc.StartAngle, 6);
		Assert.Equal(MathHelper.DegToRad(161.043545), arc.EndAngle, 6);
	}

	[Theory]
	[MemberData(nameof(PreR13DwgFilePaths))]
	public void Attributes(FileModel test)
	{
		CadDocument doc = this.getDocument(test);

		Insert insert = doc.ModelSpace.Entities.OfType<Insert>().Single(i => i.Block.Name == "MYBLOCK");
		Assert.Equal("LAYER1", insert.Layer.Name);
		Assert.Equal(920.679627, insert.InsertPoint.X, 6);
		Assert.Equal(16.352854, insert.InsertPoint.Y, 6);
		Assert.Equal(0.363374, insert.XScale, 6);

		AttributeEntity attribute = insert.Attributes.Single();
		Assert.Equal("ATTINFO", attribute.Tag);
		Assert.Equal("17", attribute.Value);
		Assert.Equal(1.816868, attribute.Height, 6);

		insert = doc.ModelSpace.Entities.OfType<Insert>().Single(i => i.Attributes.Count == 3);
		Assert.Equal("MY_BLOCK_V2", insert.Block.Name);
		Assert.Equal(
			new[] { "MULTI_LINE_ATT_001", "PRESET_ATT", "VERIFY_ATT" },
			insert.Attributes.Select(a => a.Tag));
		Assert.Equal(
			new[] { "my multi line text for the attrrib", "hello", "bla bla" },
			insert.Attributes.Select(a => a.Value));

		Assert.Equal(4, insert.Block.Entities.OfType<AttributeDefinition>().Count());
	}

	[Theory]
	[MemberData(nameof(PreR13DwgFilePaths))]
	public void CodePage(FileModel test)
	{
		CadDocument doc = this.getDocument(test);
		if (doc.Header.Version == ACadVersion.AC1009)
		{
			Assert.Equal("ANSI_1252", doc.Header.CodePage, ignoreCase: true);
			//Text in the block of the diameter dimension
			Assert.Contains(doc.BlockRecords.SelectMany(b => b.Entities).OfType<TextEntity>(), t => t.Value == "Ø45,6");
			return;
		}
		else if (doc.Header.Version == ACadVersion.AC1006)
		{
			//R10 does not store a code page
			Assert.Equal("DOS437", this.getDocument(test).Header.CodePage, ignoreCase: true);
		}
	}

	[Theory]
	[MemberData(nameof(PreR13DwgFilePaths))]
	public void Dimensions(FileModel test)
	{
		List<Dimension> dimensions = this.getDocument(test).ModelSpace.Entities.OfType<Dimension>().ToList();

		Assert.Equal(3, dimensions.OfType<DimensionLinear>().Count());
		//The linear dimension derives from the aligned one
		Assert.Equal(2, dimensions.Count(d => d.GetType() == typeof(DimensionAligned)));
		Assert.Single(dimensions.OfType<DimensionAngular2Line>());
		Assert.Single(dimensions.OfType<DimensionAngular3Pt>());
		Assert.Single(dimensions.OfType<DimensionDiameter>());
		Assert.Single(dimensions.OfType<DimensionRadius>());
		Assert.Equal(2, dimensions.OfType<DimensionOrdinate>().Count());

		Assert.All(dimensions, d => Assert.True(d.Block.IsAnonymous));

		DimensionLinear linear = dimensions.OfType<DimensionLinear>().First();
		Assert.Equal("LAYER1", linear.Layer.Name);
		Assert.Equal(360.3581, linear.DefinitionPoint.X, 6);
		Assert.Equal(44.291307, linear.DefinitionPoint.Y, 6);
		Assert.Equal(339.065951, linear.TextMiddlePoint.X, 6);
		Assert.Equal(34.454774, linear.TextMiddlePoint.Y, 6);

		Assert.True(dimensions.OfType<DimensionDiameter>().Single().IsTextUserDefinedLocation);
		Assert.Single(dimensions.OfType<DimensionOrdinate>(), d => d.IsOrdinateTypeX);
	}

	[Theory]
	[MemberData(nameof(PreR13DwgFilePaths))]
	public void EntityProperties(FileModel test)
	{
		CadDocument doc = this.getDocument(test);

		List<Point> points = doc.ModelSpace.Entities.OfType<Point>().ToList();
		Assert.Equal(1.494404, points[0].Location.X, 6);
		Assert.Equal(1.491326, points[0].Location.Y, 6);
		Assert.True(points[0].Color.IsByLayer);
		Assert.Equal(LineType.ByLayerName, points[0].LineType.Name, ignoreCase: true);

		Assert.True(points[1].Color.IsByBlock);
		Assert.Equal(LineType.ByBlockName, points[1].LineType.Name, ignoreCase: true);

		Assert.Equal("LAYER_LOCK", points[2].Layer.Name);
		Assert.Equal(new Color(2), points[2].Color);
		Assert.Equal(LineType.ContinuousName, points[2].LineType.Name, ignoreCase: true);

		Line line = doc.ModelSpace.Entities.OfType<Line>().First(l => l.LineType.Name == "ACAD_ISO02W100");
		Assert.Equal(new Color(3), line.Color);
		Assert.Equal(3.592534, line.StartPoint.X, 6);
		Assert.Equal(2.29771, line.StartPoint.Y, 6);
		Assert.Equal(6.863547, line.EndPoint.X, 6);
		Assert.Equal(2.29771, line.EndPoint.Y, 6);
	}

	[Theory]
	[MemberData(nameof(PreR13DwgFilePaths))]
	public void ModelSpace(FileModel test)
	{
		CadDocument doc = this.getDocument(test);
		List<Entity> entities = doc.ModelSpace.Entities.ToList();

		Assert.Single(entities.OfType<Arc>());
		Assert.Equal(8, entities.Count(e => e.GetType() == typeof(Circle)));
		Assert.Equal(11, entities.OfType<Dimension>().Count());
		Assert.Single(entities.OfType<Face3D>());
		Assert.Equal(45, entities.OfType<Insert>().Count());
		Assert.Equal(28, entities.OfType<Line>().Count());
		Assert.Equal(6, entities.OfType<Point>().Count());
		Assert.Equal(21, entities.OfType<Polyline2D>().Count());
		Assert.Equal(4, entities.OfType<Polyline3D>().Count());
		Assert.Single(entities.OfType<Solid>());
		Assert.Equal(29, entities.OfType<TextEntity>().Count());

		if (doc.Header.Version == ACadVersion.AC1006)
		{
			//R10 does not have polyface meshes
			Assert.Equal(155, entities.Count);
			return;
		}

		Assert.Equal(156, entities.Count);

		PolyfaceMesh mesh = entities.OfType<PolyfaceMesh>().Single();
		Assert.Equal(5, mesh.Vertices.Count);
		Assert.Equal(2, mesh.Faces.Count);
		Assert.Equal(213.692029, mesh.Vertices.First().Location.X, 6);
		Assert.Equal(2.252867, mesh.Vertices.First().Location.Y, 6);
	}

	[Theory]
	[MemberData(nameof(PreR13DwgFilePaths))]
	public void Tables(FileModel test)
	{
		CadDocument doc = this.getDocument(test);

		Assert.Equal(21, doc.Layers.Count);
		Assert.Equal(new Color(65), doc.Layers["LAYER2"].Color);
		Assert.False(doc.Layers["LAYER_OFF"].IsOn);
		Assert.True(doc.Layers["LAYER_FREEZE"].Flags.HasFlag(LayerFlags.Frozen));
		Assert.True(doc.Layers["LAYER_LOCK"].Flags.HasFlag(LayerFlags.Locked));
		Assert.Equal("ACAD_ISO02W100", doc.Layers["LAYER_LT_DASH"].LineType.Name);

		LineType lineType = doc.LineTypes["ACAD_ISO02W100"];
		Assert.Equal("ISO dash __ __ __ __ __ __ __ __ __ __ __ __ __", lineType.Description);
		Assert.Equal(new[] { 12.0, -3.0 }, lineType.Segments.Select(s => s.Length));
		Assert.Equal(15, lineType.PatternLength);

		Assert.Equal(7.5, doc.TextStyles["CUSTOM_TEXT_STYLE"].LastHeight);
		//R10 did not take the two shape files of the source
		Assert.Equal(doc.Header.Version == ACadVersion.AC1006 ? 4 : 6, doc.TextStyles.Count);

		View view = doc.Views["VIEW_CUSTOM"];
		Assert.Equal(106.915893, view.Height, 6);
		Assert.Equal(234.122393, view.Width, 6);
		Assert.Equal(65.697589, view.Center.X, 6);
		Assert.Equal(15.930092, view.Center.Y, 6);
		Assert.Equal(XYZ.AxisZ, view.Direction);
		Assert.Equal(50, view.LensLength);

		Assert.Equal(50, doc.VPorts[VPort.DefaultName].LensLength);
	}

	[Theory]
	[MemberData(nameof(PreR13DwgFilePaths))]
	public void Text(FileModel test)
	{
		CadDocument doc = this.getDocument(test);

		TextEntity text = doc.ModelSpace.Entities.OfType<TextEntity>().First();
		Assert.Equal("Hello this is a single line text", text.Value);
		Assert.Equal(147.819447, text.InsertPoint.X, 6);
		Assert.Equal(2.854975, text.InsertPoint.Y, 6);
		Assert.Equal(1, text.Height);
		Assert.Equal(TextHorizontalAlignment.Left, text.HorizontalAlignment);
		Assert.Equal("CUSTOM_TEXT_STYLE", text.Style.Name);
	}
}