using ACadSharp.Entities;
using ACadSharp.IO;
using ACadSharp.Tables;
using ACadSharp.Tests.Common;
using CSMath;
using CSMath.Extensions;
using System;
using System.IO;
using System.Linq;
using Xunit;

namespace ACadSharp.Tests.Entities;

public class DimensionDimensionLinearTests : CommonDimensionTests<DimensionLinear>
{
	public override DimensionType Type => DimensionType.Linear;

	[Fact]
	public void DefinitionPointRecalculation()
	{
		DimensionLinear aligned = new DimensionLinear
		{
			FirstPoint = XYZ.Zero,
			SecondPoint = new XYZ(10, 10, 0),
		};

		aligned.Offset = 5;

		AssertUtils.AreEqual(new XYZ(10, 15, 0), aligned.DefinitionPoint);

		aligned = new DimensionLinear
		{
			FirstPoint = XYZ.Zero,
			SecondPoint = new XYZ(10, 10, 0),
			Rotation = MathHelper.DegToRad(45),
		};

		aligned.Offset = 5;

		AssertUtils.AreEqual(new XYZ(6.464466, 13.535533, 0), aligned.DefinitionPoint);
	}

	[Theory]
	[InlineData(0, 8, false)]
	[InlineData(0, -5, false)]
	[InlineData(30, 8, false)]
	[InlineData(30, -5, false)]
	[InlineData(-45, 8, true)]
	[InlineData(-45, 2, false)]
	public void UpdateBlockProjectsBothExtensionLines(double angle, double offset, bool reverse)
	{
		double radians = MathHelper.DegToRad(angle);
		XYZ toWorld(double x, double y) => new XYZ(
			x * Math.Cos(radians) - y * Math.Sin(radians),
			x * Math.Sin(radians) + y * Math.Cos(radians),
			0);
		XYZ first = toWorld(0, 0);
		XYZ second = toWorld(10, 4);
		XYZ firstEnd = toWorld(0, offset);
		XYZ secondEnd = toWorld(10, offset);
		XYZ firstDirection = toWorld(0, Math.Sign(offset));
		XYZ secondDirection = toWorld(0, Math.Sign(offset - 4));
		var expectedLines = new[]
		{
			(reverse ? secondEnd : firstEnd, reverse ? firstEnd : secondEnd),
			(first + firstDirection, firstEnd + 2 * firstDirection),
			(second + secondDirection, secondEnd + 2 * secondDirection)
		};

		CadDocument document = new CadDocument(ACadVersion.AC1032);
		DimensionLinear dimension = new DimensionLinear
		{
			FirstPoint = reverse ? second : first,
			SecondPoint = reverse ? first : second,
			DefinitionPoint = toWorld(3, offset),
			Rotation = radians,
			Style = new DimensionStyle("dimension-test")
			{
				ExtensionLineOffset = 1,
				ExtensionLineExtension = 2,
				ScaleFactor = 1
			}
		};
		document.Entities.Add(dimension);
		dimension.UpdateBlock();
		assertCache(dimension, expectedLines, firstEnd, secondEnd);

		using MemoryStream dxf = new MemoryStream();
		DxfWriter.Write(dxf, document);
		using MemoryStream dxfInput = new MemoryStream(dxf.ToArray());
		assertCache(DxfReader.Read(dxfInput).GetCadObject<DimensionLinear>(dimension.Handle), expectedLines, firstEnd, secondEnd);

		using MemoryStream dwg = new MemoryStream();
		DwgWriter.Write(dwg, document);
		using MemoryStream dwgInput = new MemoryStream(dwg.ToArray());
		assertCache(DwgReader.Read(dwgInput).GetCadObject<DimensionLinear>(dimension.Handle), expectedLines, firstEnd, secondEnd);
	}

	private static void assertCache(DimensionLinear dimension, (XYZ Start, XYZ End)[] expectedLines, XYZ firstEnd, XYZ secondEnd)
	{
		var points = dimension.Block.Entities.OfType<Point>().ToArray();
		Assert.Contains(points, point => point.Location.DistanceFrom(firstEnd) < 1e-8);
		Assert.Contains(points, point => point.Location.DistanceFrom(secondEnd) < 1e-8);

		var lines = dimension.Block.Entities.OfType<Line>().ToArray();
		Assert.Equal(expectedLines.Length, lines.Length);
		foreach (var expected in expectedLines)
		{
			Assert.Contains(lines, line => line.StartPoint.DistanceFrom(expected.Start) < 1e-8
				&& line.EndPoint.DistanceFrom(expected.End) < 1e-8);
		}

		var arrows = dimension.Block.Entities.OfType<Solid>().ToArray();
		Assert.Equal(2, arrows.Length);
		Assert.Contains(arrows, arrow => arrow.FirstCorner.DistanceFrom(firstEnd) < 1e-8);
		Assert.Contains(arrows, arrow => arrow.FirstCorner.DistanceFrom(secondEnd) < 1e-8);
	}

	public override void GetBoundingBoxTest()
	{
	}

	protected override DimensionLinear createDim()
	{
		DimensionLinear dim = new DimensionLinear
		{
			FirstPoint = XYZ.Zero,
			SecondPoint = new XYZ(10, 10, 0),
			DefinitionPoint = new XYZ(10, 15, 0),
		};

		return dim;
	}
}