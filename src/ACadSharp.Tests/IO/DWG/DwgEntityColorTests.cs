using ACadSharp.Entities;
using ACadSharp.IO;
using ACadSharp.Objects;
using CSMath;
using System.IO;
using Xunit;

namespace ACadSharp.Tests.IO.DWG;

public class DwgEntityColorTests
{
	[Theory]
	[InlineData(ACadVersion.AC1018)]
	[InlineData(ACadVersion.AC1032)]
	public void BookColorWithTrueColorRoundtrip(ACadVersion version)
	{
		CadDocument doc = new CadDocument(version);
		BookColor book = new BookColor("TEST BOOK$MY COLOR");
		book.Color = new Color(226, 144, 0);
		doc.Colors.Add(book);

		//As read from a DXF file: the entity has the true color (420) and the book color (430)
		Line line = new Line(XYZ.Zero, new XYZ(100, 100, 0));
		line.Color = new Color(226, 144, 0);
		line.BookColor = book;
		line.LineWeight = LineWeightType.W50;
		doc.Entities.Add(line);

		MemoryStream stream = new MemoryStream();
		DwgWriter.Write(stream, doc);
		Line result = DwgReader.Read(new MemoryStream(stream.ToArray())).GetCadObject<Line>(line.Handle);

		Assert.NotNull(result);
		Assert.Equal("TEST BOOK$MY COLOR", result.BookColor?.Name);
		Assert.Equal(LineWeightType.W50, result.LineWeight);
		Assert.Equal(new XYZ(100, 100, 0), result.EndPoint);
	}
}
