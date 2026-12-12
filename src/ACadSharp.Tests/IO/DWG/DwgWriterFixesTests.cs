using ACadSharp.Entities;
using ACadSharp.IO;
using ACadSharp.Tables;
using ACadSharp.XData;
using CSMath;
using System;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;

namespace ACadSharp.Tests.IO.DWG;

public class DwgWriterFixesTests
{
	private static CadDocument roundtrip(CadDocument doc)
	{
		MemoryStream stream = new MemoryStream();
		DwgWriter.Write(stream, doc, new DwgWriterConfiguration { WriteShapes = true });
		return DwgReader.Read(new MemoryStream(stream.ToArray()));
	}

	[Fact]
	public void DimensionAndLeaderDefaultsAreAutoCadDefaults()
	{
		DimensionLinear dimension = new DimensionLinear();
		Assert.Equal(1.0, dimension.LineSpacingFactor);
		Assert.Equal(LineSpacingStyleType.AtLeast, dimension.LineSpacingStyle);
		Assert.True(new Leader().ArrowHeadEnabled);
	}

	[Fact]
	public void CaseOnlyRenameKeepsTheEntry()
	{
		CadDocument doc = new CadDocument();
		BlockRecord block = new BlockRecord("Detail");
		doc.BlockRecords.Add(block);

		block.Name = "DETAIL";
		Assert.True(doc.BlockRecords.TryGetValue("DETAIL", out BlockRecord renamed));
		Assert.Same(block, renamed);

		//Default entries may be re-cased too (R14 files store *MODEL_SPACE)
		doc.ModelSpace.Name = "*MODEL_SPACE";
		Assert.True(doc.BlockRecords.Contains(BlockRecord.ModelSpaceName));
	}

	[Theory]
	[InlineData(ACadVersion.AC1015)]
	[InlineData(ACadVersion.AC1018)]
	[InlineData(ACadVersion.AC1032)]
	public void ShapeKeepsItsStyle(ACadVersion version)
	{
		CadDocument doc = new CadDocument(version);
		TextStyle shapes = new TextStyle("SHAPES") { Filename = "shapes.shx" };
		shapes.Flags |= StyleFlags.IsShape;
		doc.TextStyles.Add(shapes);
		Shape shape = new Shape(shapes) { InsertionPoint = new XYZ(1, 2, 0), Size = 2 };
		doc.Entities.Add(shape);

		Shape read = roundtrip(doc).GetCadObject<Shape>(shape.Handle);

		Assert.NotNull(read);
		Assert.Equal("shapes.shx", read.ShapeStyle?.Filename);
	}

	[Theory]
	[InlineData(ACadVersion.AC1015)]
	[InlineData(ACadVersion.AC1018)]
	[InlineData(ACadVersion.AC1024)]
	public void SplineWithFitPointsOnlyKeepsThem(ACadVersion version)
	{
		CadDocument doc = new CadDocument(version);
		//Fit points only and a non-chord parametrization, as read from an R2013+ file
		Spline spline = new Spline { Degree = 3, KnotParametrization = KnotParametrization.SquareRoot };
		spline.FitPoints.Add(new XYZ(0, 0, 0));
		spline.FitPoints.Add(new XYZ(1, 2, 0));
		spline.FitPoints.Add(new XYZ(3, 1, 0));
		spline.FitPoints.Add(new XYZ(5, 4, 0));
		doc.Entities.Add(spline);

		Spline read = roundtrip(doc).GetCadObject<Spline>(spline.Handle);

		Assert.NotNull(read);
		Assert.Equal(spline.FitPoints, read.FitPoints);
	}

	[Fact]
	public void AsmBinaryDataIsBinary()
	{
		Assert.True(AcisEncryption.IsBinary(Encoding.ASCII.GetBytes("ASM BinaryFile4 data")));
		Assert.True(AcisEncryption.IsBinary(Encoding.ASCII.GetBytes("ACIS BinaryFile data")));
		Assert.False(AcisEncryption.IsBinary(Encoding.ASCII.GetBytes("700 0 1 0 ")));
	}

	[Theory]
	[InlineData(ACadVersion.AC1015)]
	[InlineData(ACadVersion.AC1032)]
	public void ApplicationWithoutRecordsDoesNotEndTheExtendedData(ACadVersion version)
	{
		CadDocument doc = new CadDocument(version);
		doc.AppIds.Add(new AppId("EMPTY_APP"));
		doc.AppIds.Add(new AppId("DATA_APP"));
		Line line = new Line(XYZ.Zero, new XYZ(4, 5, 6));
		doc.Entities.Add(line);
		line.ExtendedData.Add("EMPTY_APP", new ExtendedData());
		line.ExtendedData.Add("DATA_APP", new ExtendedData(new ExtendedDataRecord[] { new ExtendedDataString("kept") }));

		Line read = roundtrip(doc).GetCadObject<Line>(line.Handle);

		Assert.NotNull(read);
		Assert.Equal(new XYZ(4, 5, 6), read.EndPoint);
		Assert.Equal("kept", read.ExtendedData.Get("DATA_APP").Records.OfType<ExtendedDataString>().Single().Value);
	}
}
