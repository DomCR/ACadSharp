using ACadSharp.Entities;
using ACadSharp.IO;
using CSMath;
using System.IO;
using System.Linq;
using Xunit;

namespace ACadSharp.Tests.IO.DWG;

public class R12FormatTests
{
	private static CadDocument read(byte[] bytes) => DwgReader.Read(new MemoryStream(bytes), new DwgReaderConfiguration { Failsafe = false });

	[Fact]
	public void WritesGeometryAttributesAndMeshSequences()
	{
		var doc = LegacyFormatTests.fixture(ACadVersion.AC1009);
		LegacyFormatTests.verify(roundtrip(doc), true);
		LegacyFormatTests.verifyMeshes(roundtrip(LegacyFormatTests.meshFixture()));
	}

	private static CadDocument roundtrip(CadDocument document)
	{
		using var stream = new MemoryStream();
		DwgWriter.Write(stream, document, new DwgWriterConfiguration { CloseStream = false });
		byte[] bytes = stream.ToArray();
		using var reader = new DwgReader(new MemoryStream(bytes));
		Assert.Equal(ACadVersion.AC1009, reader.ReadHeader().Version);
		return read(bytes);
	}

	[Fact]
	public void RetainsLegacyTextAndRadians()
	{
		var doc = new CadDocument(); doc.Header.Version = ACadVersion.AC1009;
		doc.Entities.Add(new TextEntity { Value = "Grüße €", Rotation = System.Math.PI / 3, InsertPoint = new XYZ(2, 3, 4) });
		var text = Assert.Single(roundtrip(doc).Entities.OfType<TextEntity>());
		Assert.Equal("Grüße €", text.Value); Assert.Equal(System.Math.PI / 3, text.Rotation, 12); Assert.Equal(new XYZ(2, 3, 4), text.InsertPoint);
	}

}
