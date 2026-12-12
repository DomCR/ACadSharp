using ACadSharp.Classes;
using ACadSharp.Entities;
using ACadSharp.IO;
using ACadSharp.IO.DWG;
using ACadSharp.IO.DWG.DwgStreamReaders;
using ACadSharp.IO.DWG.DwgStreamWriters;
using ACadSharp.Objects;
using CSMath;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;

namespace ACadSharp.Tests.IO.DWG;

public class DwgR13R14WriterTests
{
	[Theory]
	[InlineData(ACadVersion.AC1012)]
	[InlineData(ACadVersion.AC1014)]
	[InlineData(ACadVersion.AC1015)]
	[InlineData(ACadVersion.AC1018)]
	public void TextEndsWithZeroBeforeR2007(ACadVersion version)
	{
		MemoryStream stream = new MemoryStream();
		IDwgStreamWriter writer = DwgStreamWriterBase.GetStreamWriter(version, stream, Encoding.ASCII);
		writer.WriteVariableText("AB");
		writer.WriteVariableText(string.Empty);
		writer.WriteSpearShift();

		IDwgStreamReader reader = DwgStreamReaderBase.GetStreamHandler(version, new MemoryStream(stream.ToArray()), Encoding.ASCII);
		Assert.Equal(3, reader.ReadBitShort());
		Assert.Equal(new byte[] { (byte)'A', (byte)'B', 0 }, reader.ReadBytes(3));
		Assert.Equal(0, reader.ReadBitShort());
	}

	[Fact]
	public void AutoCadR14FileStoresTheseObjectsAsClasses()
	{
		CadDocument doc = DwgReader.Read(Path.Combine(TestVariables.SamplesFolder, "sample_AC1014.dwg"));

		Assert.True(doc.Classes.Contains(DxfFileToken.EntityLwPolyline));
		Assert.True(doc.Classes.Contains(DxfFileToken.EntityHatch));
		Assert.True(doc.Classes.Contains(DxfFileToken.ObjectXRecord));
		Assert.True(doc.Classes.Contains(DxfFileToken.ObjectPlaceholder));
	}

	[Theory]
	[InlineData(ACadVersion.AC1012)]
	[InlineData(ACadVersion.AC1014)]
	public void LwPolylineHatchAndXRecordAreWrittenAsClasses(ACadVersion version)
	{
		CadDocument doc = createDocument(version, out LwPolyline pline, out Hatch hatch, out XRecord xrecord);

		//The writer adds the classes of the version
		DwgWriter.Write(new MemoryStream(), doc);

		MemoryStream stream = new MemoryStream();
		DwgObjectWriter objectWriter = new DwgObjectWriter(stream, doc, Encoding.ASCII);
		objectWriter.Write();
		byte[] objects = stream.ToArray();

		foreach (CadObject obj in new CadObject[] { pline, hatch, xrecord })
		{
			Assert.True(doc.Classes.TryGetByName(obj.ObjectName, out DxfClass dxfClass), obj.ObjectName);

			IDwgStreamReader reader = DwgStreamReaderBase.GetStreamHandler(version, new MemoryStream(objects));
			reader.Position = objectWriter.Map[obj.Handle];
			reader.ReadModularShort();
			Assert.Equal(dxfClass.ClassNumber, (short)reader.ReadObjectType());
		}
	}

	[Theory]
	[InlineData(ACadVersion.AC1012)]
	[InlineData(ACadVersion.AC1014)]
	public void R13R14Roundtrip(ACadVersion version)
	{
		CadDocument doc = createDocument(version, out _, out _, out _);

		MemoryStream stream = new MemoryStream();
		DwgWriter.Write(stream, doc);
		CadDocument read = DwgReader.Read(new MemoryStream(stream.ToArray()));

		Assert.Equal(version, read.Header.Version);
		Assert.Equal(3, read.Entities.OfType<LwPolyline>().Single().Vertices.Count);
		Assert.Single(read.Entities.OfType<Hatch>());
		Assert.True(read.RootDictionary.TryGetEntry("TEST_XRECORD", out XRecord xrecord));
		Assert.Equal("value", xrecord.Entries.Single().Value);
	}

	private static CadDocument createDocument(ACadVersion version, out LwPolyline pline, out Hatch hatch, out XRecord xrecord)
	{
		CadDocument doc = new CadDocument(version);

		pline = new LwPolyline(new XY(0, 0), new XY(1, 0), new XY(1, 1));
		doc.Entities.Add(pline);

		hatch = new Hatch { IsSolid = true };
		Hatch.BoundaryPath path = new Hatch.BoundaryPath();
		path.Edges.Add(new Hatch.BoundaryPath.Polyline
		{
			IsClosed = true,
			Vertices = { new XYZ(0, 0, 0), new XYZ(1, 0, 0), new XYZ(1, 1, 0) },
		});
		hatch.Paths.Add(path);
		doc.Entities.Add(hatch);

		xrecord = new XRecord("TEST_XRECORD");
		xrecord.CreateEntry(1, "value");
		doc.RootDictionary.Add(xrecord);

		return doc;
	}
}
