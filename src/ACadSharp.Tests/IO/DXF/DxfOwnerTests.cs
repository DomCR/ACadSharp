using ACadSharp.Entities;
using ACadSharp.IO;
using System.IO;
using System.Text;
using Xunit;

namespace ACadSharp.Tests.IO.DXF;

public class DxfOwnerTests
{
	[Fact]
	public void ReadLineWithMissingOwner()
	{
		const string dxf = "0\nSECTION\n2\nHEADER\n9\n$ACADVER\n1\nAC1015\n0\nENDSEC\n"
			+ "0\nSECTION\n2\nENTITIES\n0\nLINE\n5\nA1\n330\nFFFF\n100\nAcDbEntity\n8\n0\n"
			+ "100\nAcDbLine\n10\n0\n20\n0\n30\n0\n11\n10\n21\n0\n31\n0\n0\nENDSEC\n0\nEOF\n";
		using var stream = new MemoryStream(Encoding.ASCII.GetBytes(dxf));
		var line = Assert.IsType<Line>(Assert.Single(DxfReader.Read(stream).Entities));
		Assert.Equal(10d, line.EndPoint.X);
	}
}
