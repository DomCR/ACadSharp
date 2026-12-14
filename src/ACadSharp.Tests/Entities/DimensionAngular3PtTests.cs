using ACadSharp.Entities;
using CSMath;
using Xunit;

namespace ACadSharp.Tests.Entities;

public class DimensionAngular3PtTests : CommonDimensionTests<DimensionAngular3Pt>
{
	public override DimensionType Type => DimensionType.Angular3Point;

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
