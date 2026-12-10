using ACadSharp.Entities;
using ACadSharp.IO;
using ACadSharp.Tests.Common;
using CSMath;
using CSMath.Extensions;
using System;
using System.IO;
using System.Linq;
using Xunit;

namespace ACadSharp.Tests.Entities;

public class DimensionAngular2LineTests : CommonDimensionTests<DimensionAngular2Line>
{
	public override DimensionType Type => DimensionType.Angular;

	[Fact]
	public void CenterTest()
	{
		var dim = this.createDim();

		AssertUtils.AreEqual(XYZ.Zero, dim.Center);
	}

	public override void GetBoundingBoxTest()
	{
		var dim = this.createDim();
		BoundingBox b = dim.GetBoundingBox();

		Assert.Equal(new BoundingBox(XYZ.Zero, XYZ.AxisX), b);
	}

	[Fact]
	public void MeasurementTest()
	{
		var dim = this.createDim();

		Assert.Equal(MathHelper.HalfPI, dim.Measurement);
	}

	[Fact]
	public void MeasurementTest_DimensionArc_BetweenVectors()
	{
		var dim = this.createDim();
		dim.DefinitionPoint = XYZ.AxisX; // 0°
		dim.SecondPoint = new XYZ(1, 1, 0).Normalize(); // 45°
		dim.DimensionArc = new XYZ(1, 0.5f, 0); // somewhere between

		Assert.Equal(MathHelper.HalfPI * 0.5f, dim.Measurement);
	}

	[Fact]
	public void MeasurementTest_DimensionArc_After2ndVector()
	{
		var dim = this.createDim();
		dim.DefinitionPoint = XYZ.AxisX; // 0°
		dim.SecondPoint = new XYZ(1, 1, 0).Normalize(); // 45°
		dim.DimensionArc = new XYZ(0, 1, 0).Normalize(); //After 2nd vector

		Assert.Equal(MathHelper.HalfPI * 1.5f, dim.Measurement);
	}

	[Fact]
	public void MeasurementTest_DimensionArc_BetweenMirroredVector()
	{
		var dim = this.createDim();
		dim.DefinitionPoint = XYZ.AxisX; // 0°
		dim.SecondPoint = new XYZ(1, 1, 0).Normalize(); // 45°
		dim.DimensionArc = new XYZ(-1, -0.5f, 0); // somewhere between

		Assert.Equal(MathHelper.HalfPI * 0.5f, dim.Measurement);
	}

	[Fact]
	public void MeasurementTest_DimensionArc_BeforeFirstVector()
	{
		var dim = this.createDim();
		dim.DefinitionPoint = XYZ.AxisX; // 0°
		dim.SecondPoint = new XYZ(1, 1, 0).Normalize(); // 45°
		dim.DimensionArc = new XYZ(0, -1, 0).Normalize(); //After 2nd vector

		Assert.Equal(MathHelper.HalfPI * 1.5f, dim.Measurement);
	}

	[Fact]
	public void MeasurementTest_ZeroLengthVector()
	{
		var dim = new DimensionAngular2Line();

		Assert.Equal(0.0, dim.Measurement);

		dim = this.createDim();
		dim.SecondPoint = dim.FirstPoint;

		Assert.Equal(0.0, dim.Measurement);

		dim = this.createDim();
		dim.DefinitionPoint = dim.AngleVertex;

		Assert.Equal(0.0, dim.Measurement);
	}

	[Theory]
	[InlineData(60, false)]
	[InlineData(120, false)]
	[InlineData(60, true)]
	[InlineData(120, true)]
	public void MeasurementUsesArcPointInOcs(double degrees, bool tilted)
	{
		double angle = MathHelper.DegToRad(degrees);
		XYZ center = new XYZ(60, 25, 70);
		XYZ localY = tilted ? XYZ.AxisZ : XYZ.AxisY;
		XYZ arcCenter = tilted ? new XYZ(60, 70, -25) : center;
		XYZ arcPoint = arcCenter + new XYZ(12 * Math.Cos(angle / 2), 12 * Math.Sin(angle / 2), 0);
		DimensionAngular2Line dimension = new DimensionAngular2Line
		{
			FirstPoint = center,
			SecondPoint = center + 10 * XYZ.AxisX,
			AngleVertex = center,
			DefinitionPoint = center + 10 * Math.Cos(angle) * XYZ.AxisX + 10 * Math.Sin(angle) * localY,
			Normal = tilted ? -XYZ.AxisY : XYZ.AxisZ,
			DimensionArc = arcPoint,
			InsertionPoint = new XYZ(0, 0, arcPoint.Z)
		};
		CadDocument doc = new CadDocument(ACadVersion.AC1032);
		doc.Entities.Add(dimension);
		assertArcMeasurement(dimension, arcPoint, angle);

		using MemoryStream dxf = new MemoryStream();
		DxfWriter.Write(dxf, doc);
		using MemoryStream dxfInput = new MemoryStream(dxf.ToArray());
		assertArcMeasurement(DxfReader.Read(dxfInput).GetCadObject<DimensionAngular2Line>(dimension.Handle), arcPoint, angle);

		using MemoryStream dwg = new MemoryStream();
		DwgWriter.Write(dwg, doc);
		using MemoryStream dwgInput = new MemoryStream(dwg.ToArray());
		assertArcMeasurement(DwgReader.Read(dwgInput).GetCadObject<DimensionAngular2Line>(dimension.Handle), arcPoint, angle);
	}

	private static void assertArcMeasurement(DimensionAngular2Line dimension, XYZ arcPoint, double angle)
	{
		Assert.True(dimension.DimensionArc.DistanceFrom(arcPoint) < 1e-9);
		Assert.Equal(angle, dimension.Measurement, 10);
	}

	public override void UpdateBlockTests()
	{
	}

	[Fact]
	public void WriteDwgZeroLengthVectorTest()
	{
		CadDocument doc = new CadDocument();
		doc.Entities.Add(new DimensionAngular2Line());

		MemoryStream ms = new MemoryStream();
		DwgWriter.Write(ms, doc);
		using MemoryStream readStream = new MemoryStream(ms.ToArray());
		CadDocument rt = DwgReader.Read(readStream);

		DimensionAngular2Line result = rt.Entities.OfType<DimensionAngular2Line>().Single();

		Assert.Equal(0.0, result.Measurement);
	}

	protected override DimensionAngular2Line createDim()
	{
		DimensionAngular2Line angular = new DimensionAngular2Line();
		angular.FirstPoint = XYZ.Zero;
		angular.SecondPoint = XYZ.AxisX;

		angular.AngleVertex = XYZ.Zero;
		angular.DefinitionPoint = XYZ.AxisY;

		return angular;
	}
}