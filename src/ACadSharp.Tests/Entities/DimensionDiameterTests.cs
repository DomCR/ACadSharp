using ACadSharp.Entities;
using CSMath;
using System.Linq;
using Xunit;

namespace ACadSharp.Tests.Entities;

public class DimensionDiameterTests : CommonDimensionTests<DimensionDiameter>
{
	public override DimensionType Type => DimensionType.Diameter;

	[Theory]
	[InlineData('.', "12.5")]
	[InlineData(',', "12,5")]
	public void UpdateBlockUsesStyleDecimalSeparator(char separator, string expected)
	{
		var dim = new DimensionDiameter { DefinitionPoint = new XYZ(12.5, 0, 0) };
		dim.Style.DecimalSeparator = separator;
		dim.Style.DecimalPlaces = 1;

		dim.UpdateBlock();

		Assert.Equal(expected, dim.Block.Entities.OfType<MText>().Single().PlainText);
	}

	public override void GetBoundingBoxTest()
	{
	}

	protected override DimensionDiameter createDim()
	{
		return new DimensionDiameter
		{
			AngleVertex = new XYZ(10, 10, 0),
		};
	}
}
