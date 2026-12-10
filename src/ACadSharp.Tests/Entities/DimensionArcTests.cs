using ACadSharp.Entities;
using CSMath;
using System;
using Xunit;

namespace ACadSharp.Tests.Entities;

public class DimensionArcTests : CommonDimensionTests<DimensionArc>
{
	public override DimensionType Type => DimensionType.Angular3Point;

	[Theory]
	[InlineData(0, 90, false, 90)]
	[InlineData(90, 0, false, 270)]
	[InlineData(350, 20, false, 30)]
	[InlineData(20, 350, false, 330)]
	[InlineData(0, 90, true, 270)]
	[InlineData(90, 0, true, 90)]
	public void MeasurementFollowsDirectedArc(double startDegrees, double endDegrees, bool reversedNormal, double sweepDegrees)
	{
		const double radius = 10;
		double start = MathHelper.DegToRad(startDegrees);
		double end = MathHelper.DegToRad(endDegrees);
		DimensionArc dimension = new DimensionArc
		{
			Center = XYZ.Zero,
			FirstPoint = new XYZ(radius * Math.Cos(start), radius * Math.Sin(start), 0),
			SecondPoint = new XYZ(radius * Math.Cos(end), radius * Math.Sin(end), 0),
			Normal = reversedNormal ? -XYZ.AxisZ : XYZ.AxisZ
		};

		Assert.Equal(radius * MathHelper.DegToRad(sweepDegrees), dimension.Measurement, 10);
	}

	public override void GetBoundingBoxTest()
	{
	}

	[Fact]
	public void MeasurementTest_ZeroLengthVector()
	{
		var dim = new DimensionArc();

		Assert.Equal(0.0, dim.Measurement);

		dim.SecondPoint = XYZ.AxisX;

		Assert.Equal(0.0, dim.Measurement);

		dim.SecondPoint = XYZ.Zero;
		dim.FirstPoint = XYZ.AxisY;

		Assert.Equal(0.0, dim.Measurement);
	}

	public override void UpdateBlockTests()
	{
	}
}
