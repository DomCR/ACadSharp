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
	[InlineData(0, 0)]
	[InlineData(30, 0)]
	[InlineData(-30, 0)]
	[InlineData(30, 90)]
	[InlineData(-30, 90)]
	[InlineData(0, 45)]
	[InlineData(30, 45)]
	[InlineData(-30, 45)]
	public void MeasurementFollowsUcsAxes(double rotationDegrees, double tiltDegrees)
	{
		double angle = MathHelper.DegToRad(rotationDegrees);
		double x = 3 * Math.Cos(angle) - 7 * Math.Sin(angle);
		double y = 3 * Math.Sin(angle) + 7 * Math.Cos(angle);
		XYZ origin = new XYZ(10, 20, 30);
		double tilt = MathHelper.DegToRad(tiltDegrees);
		XYZ ocsY = new XYZ(0, Math.Cos(tilt), Math.Sin(tilt));
		DimensionOrdinate ordinate = new DimensionOrdinate
		{
			DefinitionPoint = origin,
			FeatureLocation = origin + x * XYZ.AxisX + y * ocsY,
			Normal = new XYZ(0, -Math.Sin(tilt), Math.Cos(tilt)),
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
