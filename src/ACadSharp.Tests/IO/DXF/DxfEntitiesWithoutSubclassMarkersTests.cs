using ACadSharp.Entities;
using ACadSharp.IO;
using CSMath;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;

namespace ACadSharp.Tests.IO.DXF;

public class DxfEntitiesWithoutSubclassMarkersTests
{
	[Theory]
	[InlineData("AC1009")]
	[InlineData("AC1015")]
	[InlineData("AC1018")]
	[InlineData("AC1032")]
	[InlineData(null)]
	public void ReadEntitiesWithoutSubclassMarkers(string version)
	{
		// A minimal writer leaves out the subclass markers (group 100) and writes a HEADER with $ACADVER alone, or none.
		List<string> groups = new List<string>();
		if (version != null)
		{
			groups.AddRange(new[] { "0", "SECTION", "2", "HEADER", "9", "$ACADVER", "1", version, "0", "ENDSEC" });
		}

		groups.AddRange(new[]
		{
			"0", "SECTION",
			"2", "ENTITIES",
			"0", "LINE", "8", "0", "10", "1", "20", "2", "30", "0", "11", "5", "21", "6", "31", "0",
			"0", "CIRCLE", "8", "0", "10", "7", "20", "8", "30", "0", "40", "2",
			"0", "ARC", "8", "0", "10", "10", "20", "20", "30", "0", "40", "3", "50", "0", "51", "90",
			"0", "POINT", "8", "0", "10", "3", "20", "4", "30", "0",
			"0", "ENDSEC",
			"0", "EOF",
		});

		CadDocument doc;
		using (MemoryStream stream = new MemoryStream(Encoding.ASCII.GetBytes(string.Join("\n", groups))))
		using (DxfReader reader = new DxfReader(stream))
		{
			doc = reader.Read();
		}

		Line line = doc.Entities.OfType<Line>().Single();
		Assert.Equal(new XYZ(1, 2, 0), line.StartPoint);
		Assert.Equal(new XYZ(5, 6, 0), line.EndPoint);

		Circle circle = doc.Entities.OfType<Circle>().Single(c => c is not Arc);
		Assert.Equal(new XYZ(7, 8, 0), circle.Center);
		Assert.Equal(2, circle.Radius);

		Arc arc = doc.Entities.OfType<Arc>().Single();
		Assert.Equal(new XYZ(10, 20, 0), arc.Center);
		Assert.Equal(3, arc.Radius);
		Assert.Equal(0, arc.StartAngle);
		Assert.Equal(MathHelper.HalfPI, arc.EndAngle, 12);

		Point point = doc.Entities.OfType<Point>().Single();
		Assert.Equal(new XYZ(3, 4, 0), point.Location);
	}
}
