using ACadSharp.Entities;
using ACadSharp.IO;
using ACadSharp.Tests.Common;
using CSMath;
using CSMath.Extensions;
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