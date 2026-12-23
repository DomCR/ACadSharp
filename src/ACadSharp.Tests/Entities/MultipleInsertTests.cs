using ACadSharp.Entities;
using ACadSharp.Tables;
using CSMath;
using System;
using System.Linq;
using Xunit;

namespace ACadSharp.Tests.Entities;

public class MultipleInsertTests
{
	[Fact]
	public void ExplodeRotatedArray()
	{
		var block = new BlockRecord("Grid");
		block.Entities.Add(new Line { StartPoint = XYZ.Zero, EndPoint = XYZ.AxisX });
		var insert = new Insert(block)
		{
			RowCount = 2,
			ColumnCount = 3,
			RowSpacing = 10,
			ColumnSpacing = 20,
			Rotation = Math.PI / 2,
			XScale = 2,
			InsertPoint = new XYZ(3, 4, 0)
		};

		var lines = insert.Explode().Cast<Line>().ToArray();
		Assert.Equal(6, lines.Length);
		for (int i = 0; i < lines.Length; i++)
		{
			double x = 3 - (i / 3) * 10;
			double y = 4 + (i % 3) * 20;
			Assert.Equal(x, lines[i].StartPoint.X, 8);
			Assert.Equal(y, lines[i].StartPoint.Y, 8);
			Assert.Equal(x, lines[i].EndPoint.X, 8);
			Assert.Equal(y + 2, lines[i].EndPoint.Y, 8);
		}
	}
}
