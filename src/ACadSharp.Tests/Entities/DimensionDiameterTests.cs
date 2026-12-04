using ACadSharp.Entities;
using ACadSharp.Tables;
using CSMath;
using Xunit;

namespace ACadSharp.Tests.Entities;

public class DimensionDiameterTests : CommonDimensionTests<DimensionDiameter>
{
	public override DimensionType Type => DimensionType.Diameter;

	public override void GetBoundingBoxTest()
	{
	}

	[Fact]
	public void GetMeasurementTextUsesLinearUnits()
	{
		DimensionDiameter dim = new DimensionDiameter
		{
			AngleVertex = new XYZ(10, 0, 0)
		};
		DimensionStyle style = new DimensionStyle
		{
			DecimalPlaces = 0,
			LinearScaleFactor = 2,
			Prefix = "D="
		};

		Assert.Equal("D=20", dim.GetMeasurementText(style));
	}

	protected override DimensionDiameter createDim()
	{
		return new DimensionDiameter
		{
			AngleVertex = new XYZ(10, 10, 0),
		};
	}
}
