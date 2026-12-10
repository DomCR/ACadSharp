using ACadSharp.Entities;
using CSMath;
using Xunit;

namespace ACadSharp.Tests.Entities;

public class DimensionAngular3PtTests : CommonDimensionTests<DimensionAngular3Pt>
{
	public override DimensionType Type => DimensionType.Angular3Point;

	[Theory]
	[InlineData(false, false, 90)]
	[InlineData(false, true, 270)]
	[InlineData(true, false, 90)]
	[InlineData(true, true, 270)]
	public void MeasurementFollowsDimensionArc(bool reverseLegs, bool reflex, double degrees)
	{
		XYZ xLeg = new XYZ(10, 0, 0);
		XYZ zLeg = new XYZ(0, 0, 10);
		XYZ arc = new XYZ(5, 0, 5);
		DimensionAngular3Pt dimension = new DimensionAngular3Pt
		{
			Normal = -XYZ.AxisY,
			FirstPoint = reverseLegs ? zLeg : xLeg,
			SecondPoint = reverseLegs ? xLeg : zLeg,
			AngleVertex = XYZ.Zero,
			DefinitionPoint = reflex ? -arc : arc
		};

		Assert.Equal(MathHelper.DegToRad(degrees), dimension.Measurement, 12);
	}

	public override void GetBoundingBoxTest()
	{
	}

	[Fact]
	public void MeasurementTest_ZeroLengthVector()
	{
		var dim = new DimensionAngular3Pt();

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
