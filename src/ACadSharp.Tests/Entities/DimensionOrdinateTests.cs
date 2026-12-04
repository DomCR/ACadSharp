using ACadSharp.Entities;
using CSMath;
using System;
using Xunit;

namespace ACadSharp.Tests.Entities;

public class DimensionOrdinateTests : CommonDimensionTests<DimensionOrdinate>
{
	public override DimensionType Type => DimensionType.Ordinate;

	public override void GetBoundingBoxTest()
	{
	}

	[Theory]
	[InlineData(0, false)]
	[InlineData(30, false)]
	[InlineData(-30, false)]
	[InlineData(30, true)]
	[InlineData(-30, true)]
	public void MeasurementFollowsUcsAxes(double rotationDegrees, bool tilted)
	{
		double angle = MathHelper.DegToRad(rotationDegrees);
		double x = 3 * Math.Cos(angle) - 7 * Math.Sin(angle);
		double y = 3 * Math.Sin(angle) + 7 * Math.Cos(angle);
		XYZ origin = new XYZ(10, 20, 30);
		DimensionOrdinate ordinate = new DimensionOrdinate
		{
			DefinitionPoint = origin,
			FeatureLocation = origin + (tilted ? new XYZ(x, 0, y) : new XYZ(x, y, 0)),
			Normal = tilted ? -XYZ.AxisY : XYZ.AxisZ,
			HorizontalDirection = -angle,
			IsOrdinateTypeX = true
		};

		Assert.Equal(3.0, ordinate.Measurement, 10);
		ordinate.IsOrdinateTypeX = false;
		Assert.Equal(7.0, ordinate.Measurement, 10);
	}

	[Fact]
	public void IsOrdinateTypeXTest()
	{
		DimensionOrdinate aligned = new DimensionOrdinate();

		Assert.False(aligned.Flags.HasFlag(DimensionType.OrdinateTypeX));

		aligned.IsOrdinateTypeX = true;

		Assert.True(aligned.Flags.HasFlag(DimensionType.OrdinateTypeX));
	}
}
