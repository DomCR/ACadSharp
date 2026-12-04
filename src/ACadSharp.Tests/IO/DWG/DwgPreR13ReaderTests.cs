﻿using ACadSharp.Entities;
using ACadSharp.IO;
using ACadSharp.Tables;
using CSMath;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace ACadSharp.Tests.IO.DWG;

/// <summary>
/// Drawings older than R13: R10 (AC1006) and R11/R12 (AC1009).
/// </summary>
/// <remarks>
/// Both samples come from sample_AC1009_ascii.dxf, the expected values are the ones in that file.
/// </remarks>
public class DwgPreR13ReaderTests : IOTestsBase
{
	public static TheoryData<ACadVersion> PreR13Versions { get; } = new()
	{
		ACadVersion.AC1006,
		ACadVersion.AC1009
	};

	public DwgPreR13ReaderTests(ITestOutputHelper output) : base(output)
	{
	}

	[Theory]
	[MemberData(nameof(PreR13Versions))]
	public void AnonymousBlocks(ACadVersion version)
	{
		CadDocument doc = this.read(version);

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
	[MemberData(nameof(PreR13Versions))]
	public void Arc(ACadVersion version)
	{
		Arc arc = this.read(version).ModelSpace.Entities.OfType<Arc>().Single();

		Assert.Equal(56.351792, arc.Center.X, 6);
		Assert.Equal(4.697602, arc.Center.Y, 6);
		Assert.Equal(3.044494, arc.Radius, 6);
		Assert.Equal(MathHelper.DegToRad(341.043545), arc.StartAngle, 6);
		Assert.Equal(MathHelper.DegToRad(161.043545), arc.EndAngle, 6);
	}

	[Theory]
	[MemberData(nameof(PreR13Versions))]
	public void Attributes(ACadVersion version)
	{
		CadDocument doc = this.read(version);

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

	[Fact]
	public void CodePage()
	{
		CadDocument doc = this.read(ACadVersion.AC1009);
		Assert.Equal("ANSI_1252", doc.Header.CodePage, ignoreCase: true);
		//Text in the block of the diameter dimension
		Assert.Contains(doc.BlockRecords.SelectMany(b => b.Entities).OfType<TextEntity>(), t => t.Value == "Ø45,6");

		//R10 does not store a code page
		Assert.Equal("DOS437", this.read(ACadVersion.AC1006).Header.CodePage, ignoreCase: true);
	}

	[Fact]
	public void CreateDefaults()
	{
		string path = this.getPath(ACadVersion.AC1006);

		//R10 has no table for the applications
		Assert.Empty(DwgReader.Read(path).AppIds);

		DwgReaderConfiguration configuration = new DwgReaderConfiguration();
		configuration.CreateDefaults = true;

		CadDocument doc = DwgReader.Read(path, configuration);

		Assert.True(doc.AppIds.Contains(AppId.DefaultName));
	}

	[Theory]
	[MemberData(nameof(PreR13Versions))]
	public void Dimensions(ACadVersion version)
	{
		List<Dimension> dimensions = this.read(version).ModelSpace.Entities.OfType<Dimension>().ToList();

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

	[Fact]
	public void DimensionDefinitionPointsR12()
	{
		//The R10 sample does not have these points
		List<Dimension> dimensions = this.read(ACadVersion.AC1009).ModelSpace.Entities.OfType<Dimension>().ToList();

		DimensionLinear linear = dimensions.OfType<DimensionLinear>().First();
		Assert.Equal(330.289059, linear.FirstPoint.X, 6);
		Assert.Equal(2.941179, linear.FirstPoint.Y, 6);
		Assert.Equal(364.487264, linear.SecondPoint.X, 6);
		Assert.Equal(37.139384, linear.SecondPoint.Y, 6);
		Assert.Equal(MathHelper.DegToRad(30), linear.Rotation, 6);

		DimensionAngular3Pt angular = dimensions.OfType<DimensionAngular3Pt>().Single();
		Assert.Equal(455.682478, angular.FirstPoint.X, 6);
		Assert.Equal(8.64088, angular.FirstPoint.Y, 6);
		Assert.Equal(444.283076, angular.SecondPoint.X, 6);
		Assert.Equal(37.139384, angular.SecondPoint.Y, 6);
		Assert.Equal(438.583375, angular.AngleVertex.X, 6);
		Assert.Equal(14.340581, angular.AngleVertex.Y, 6);
	}

	[Fact]
	public void DimensionStylesR12()
	{
		CadDocument doc = this.read(ACadVersion.AC1009);

		Assert.Equal(6, doc.DimensionStyles.Count);

		DimensionStyle style = doc.DimensionStyles["CUSTOM_DIM_STYLE"];
		Assert.Equal(new Color(86), style.DimensionLineColor);
		Assert.Equal(new Color(183), style.ExtensionLineColor);
		Assert.Equal(new Color(151), style.TextColor);
		Assert.Equal(0.18, style.ArrowSize);
		Assert.Equal(0.09, style.DimensionLineGap);

		style = doc.DimensionStyles["CUSTOM_STYLE_LTYPES"];
		Assert.Equal(new Color(4), style.DimensionLineColor);
		Assert.Equal(new Color(6), style.ExtensionLineColor);
		Assert.True(style.TextColor.IsByBlock);
		Assert.Equal("_BOXBLANK", style.ArrowBlock.Name);

		Assert.Equal("CUSTOM_STYLE_LTYPES", doc.Header.CurrentDimensionStyleName);
		Assert.Equal(style, doc.Header.CurrentDimensionStyle);
	}

	[Theory]
	[MemberData(nameof(PreR13Versions))]
	public void EntityProperties(ACadVersion version)
	{
		CadDocument doc = this.read(version);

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
	[MemberData(nameof(PreR13Versions))]
	public void ModelSpace(ACadVersion version)
	{
		CadDocument doc = this.read(version);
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

		if (version == ACadVersion.AC1006)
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
	[MemberData(nameof(PreR13Versions))]
	public void NoNotifications(ACadVersion version)
	{
		List<NotificationEventArgs> notifications = new();
		CadDocument doc = DwgReader.Read(this.getPath(version), this._dwgConfiguration, (sender, e) =>
		{
			this._output.WriteLine($"[{e.NotificationType}] {e.Message}");
			notifications.Add(e);
		});

		Assert.Equal(version, doc.Header.Version);
		Assert.Empty(notifications);
	}

	[Fact]
	public void PaperSpaceR12()
	{
		CadDocument doc = this.read(ACadVersion.AC1009);

		List<Viewport> viewports = doc.PaperSpace.Entities.OfType<Viewport>().ToList();
		Assert.Equal(2, viewports.Count);

		Assert.Equal(1, viewports[0].Id);
		Assert.Equal(7.981303, viewports[0].Center.X, 6);
		Assert.Equal(3.967192, viewports[0].Center.Y, 6);
		Assert.Equal(23.757575, viewports[0].Width, 6);
		Assert.Equal(8.747244, viewports[0].Height, 6);

		Assert.Equal(2, viewports[1].Id);
		Assert.Equal(5.68, viewports[1].Center.X, 6);
		Assert.Equal(3.966667, viewports[1].Center.Y, 6);
		Assert.Equal(9.087999, viewports[1].Width, 6);
		Assert.Equal(6.346667, viewports[1].Height, 6);

		Assert.DoesNotContain(doc.ModelSpace.Entities, e => e is Viewport);
	}

	[Theory]
	[MemberData(nameof(PreR13Versions))]
	public void ReadHeader(ACadVersion version)
	{
		using (DwgReader reader = new DwgReader(this.getPath(version)))
		{
			Assert.Equal(version, reader.ReadHeader().Version);
			//The drawings don't have a preview
			Assert.Null(reader.ReadPreview());
			Assert.NotNull(reader.ReadSummaryInfo());
		}
	}

	[Theory]
	[MemberData(nameof(PreR13Versions))]
	public void Tables(ACadVersion version)
	{
		CadDocument doc = this.read(version);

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
		Assert.Equal(version == ACadVersion.AC1006 ? 4 : 6, doc.TextStyles.Count);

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
	[MemberData(nameof(PreR13Versions))]
	public void Text(ACadVersion version)
	{
		CadDocument doc = this.read(version);

		TextEntity text = doc.ModelSpace.Entities.OfType<TextEntity>().First();
		Assert.Equal("Hello this is a single line text", text.Value);
		Assert.Equal(147.819447, text.InsertPoint.X, 6);
		Assert.Equal(2.854975, text.InsertPoint.Y, 6);
		Assert.Equal(1, text.Height);
		Assert.Equal(TextHorizontalAlignment.Left, text.HorizontalAlignment);
		Assert.Equal("CUSTOM_TEXT_STYLE", text.Style.Name);
	}

	[Theory]
	[MemberData(nameof(PreR13Versions))]
	public void TruncatedDrawingFailsafe(ACadVersion version)
	{
		byte[] data = File.ReadAllBytes(this.getPath(version));

		//Cut inside the blocks section, its start is stored at 0x1C
		int blocksStart = BitConverter.ToInt32(data, 0x1C);
		byte[] truncated = data.Take(blocksStart + 40).ToArray();

		List<NotificationEventArgs> notifications = new();
		using MemoryStream stream = new MemoryStream(truncated);
		CadDocument doc = DwgReader.Read(stream, (sender, e) => notifications.Add(e));

		Assert.NotNull(doc);
		Assert.NotEmpty(notifications);
	}

	private string getPath(ACadVersion version)
	{
		return Path.Combine(TestVariables.SamplesFolder, $"sample_{version}.dwg");
	}

	private CadDocument read(ACadVersion version)
	{
		return DwgReader.Read(this.getPath(version), this._dwgConfiguration, this.onNotification);
	}
}
