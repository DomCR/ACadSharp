using ACadSharp.Entities;
using ACadSharp.IO;
using ACadSharp.Tables;
using ACadSharp.Tests.Common;
using CSMath;
using CSMath.Extensions;
using System.IO;
using System.Linq;
using Xunit;

namespace ACadSharp.Tests.Entities;

public class DimensionAlignedTests : CommonDimensionTests<DimensionAligned>
{
	public override DimensionType Type => DimensionType.Aligned;

	[Fact]
	public void DefinitionPointRecalculation()
	{
		DimensionAligned aligned = new DimensionAligned
		{
			FirstPoint = new CSMath.XYZ(1, 0, 0),
			SecondPoint = new CSMath.XYZ(5, 0, 0),
		};

		aligned.Offset = 5;

		Assert.True((aligned.DefinitionPoint - aligned.SecondPoint).IsPerpendicular(aligned.SecondPoint));
		AssertUtils.AreEqual(new XYZ(5, 5, 0), aligned.DefinitionPoint);
	}

	[Theory]
	[InlineData(5, false, false)]
	[InlineData(-5, false, false)]
	[InlineData(5, true, false)]
	[InlineData(-5, true, false)]
	[InlineData(5, false, true)]
	[InlineData(-5, false, true)]
	[InlineData(5, true, true)]
	[InlineData(-5, true, true)]
	public void UpdateBlockUsesBothDimensionEnds(double y, bool reverse, bool namedArrows)
	{
		CadDocument document = new CadDocument(ACadVersion.AC1032);
		XYZ first = new XYZ(reverse ? 10 : 0, 0, 0);
		XYZ second = new XYZ(reverse ? 0 : 10, 0, 0);
		XYZ displacement = new XYZ(0, y, 0);
		DimensionStyle style = new DimensionStyle("dimension-test")
		{
			ExtensionLineOffset = 1,
			ExtensionLineExtension = 2,
			ScaleFactor = 1
		};
		if (namedArrows)
		{
			style.DimArrow1 = new BlockRecord("first-arrow");
			style.DimArrow2 = new BlockRecord("second-arrow");
		}

		DimensionAligned dimension = new DimensionAligned(first, second)
		{
			DefinitionPoint = second + displacement,
			Style = style
		};
		document.Entities.Add(dimension);
		dimension.UpdateBlock();
		assertCache(dimension, first, second, displacement, namedArrows);

		using MemoryStream dxf = new MemoryStream();
		DxfWriter.Write(dxf, document);
		using MemoryStream dxfInput = new MemoryStream(dxf.ToArray());
		assertCache(DxfReader.Read(dxfInput).GetCadObject<DimensionAligned>(dimension.Handle), first, second, displacement, namedArrows);

		using MemoryStream dwg = new MemoryStream();
		DwgWriter.Write(dwg, document);
		using MemoryStream dwgInput = new MemoryStream(dwg.ToArray());
		assertCache(DwgReader.Read(dwgInput).GetCadObject<DimensionAligned>(dimension.Handle), first, second, displacement, namedArrows);
	}

	private static void assertCache(DimensionAligned dimension, XYZ first, XYZ second, XYZ displacement, bool namedArrows)
	{
		XYZ firstEnd = first + displacement;
		XYZ secondEnd = second + displacement;
		XYZ extension = displacement.Normalize();
		var entities = dimension.Block.Entities;
		Assert.Equal(new[] { first, second, firstEnd, secondEnd }, entities.OfType<Point>().Select(point => point.Location));
		Assert.Equal(
			new[] { (firstEnd, secondEnd), (first + extension, firstEnd + 2 * extension), (second + extension, secondEnd + 2 * extension) },
			entities.OfType<Line>().Select(line => (line.StartPoint, line.EndPoint)));

		if (namedArrows)
		{
			Assert.Equal(
				new[] { ("first-arrow", firstEnd), ("second-arrow", secondEnd) },
				entities.OfType<Insert>().Select(arrow => (arrow.Block.Name, arrow.InsertPoint)));
		}
		else
		{
			Assert.Equal(new[] { firstEnd, secondEnd }, entities.OfType<Solid>().Select(arrow => arrow.FirstCorner));
		}
	}

	public override void GetBoundingBoxTest()
	{
		var dim = this.createDim();
		BoundingBox b = dim.GetBoundingBox();

		Assert.Equal(new BoundingBox(XYZ.Zero, new XYZ(10, 0, 0)), b);
	}

	protected override DimensionAligned createDim()
	{
		DimensionAligned dim = new DimensionAligned(XYZ.Zero, new XYZ(10, 0, 0));

		return dim;
	}
}