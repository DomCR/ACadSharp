using ACadSharp.Entities;
using ACadSharp.IO;
using ACadSharp.Objects;
using ACadSharp.Tables;
using CSMath;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;

namespace ACadSharp.Tests.IO.DXF;

public class DxfR12ReaderTests
{
	private static CadDocument readDxf(string entities)
	{
		string dxf = "0\nSECTION\n2\nHEADER\n9\n$ACADVER\n1\nAC1009\n0\nENDSEC\n"
			+ "0\nSECTION\n2\nENTITIES\n" + entities + "0\nENDSEC\n0\nEOF\n";
		return DxfReader.Read(new MemoryStream(Encoding.ASCII.GetBytes(dxf)));
	}

	[Fact]
	public void PaperSpaceEntitiesGoToThePaperSpace()
	{
		CadDocument doc = readDxf(
			"0\nLINE\n8\n0\n10\n0.0\n20\n0.0\n30\n0.0\n11\n1.0\n21\n1.0\n31\n0.0\n"
			+ "0\nLINE\n8\n0\n67\n1\n10\n0.0\n20\n0.0\n30\n0.0\n11\n2.0\n21\n2.0\n31\n0.0\n");

		Assert.Single(doc.ModelSpace.Entities.OfType<Line>());
		Line paper = Assert.Single(doc.PaperSpace.Entities.OfType<Line>());
		Assert.Equal(new XYZ(2, 2, 0), paper.EndPoint);
	}

	[Fact]
	public void AttributesBelongToTheInsertTheyFollow()
	{
		CadDocument doc = readDxf(
			"0\nINSERT\n8\n0\n66\n1\n2\nBLOCK_A\n10\n5.0\n20\n5.0\n30\n0.0\n"
			+ "0\nATTRIB\n8\n0\n10\n5.0\n20\n5.0\n30\n0.0\n40\n1.0\n1\nFIRST VALUE\n2\nTAG_1\n70\n0\n"
			+ "0\nATTRIB\n8\n0\n10\n5.0\n20\n6.0\n30\n0.0\n40\n1.0\n1\nSECOND VALUE\n2\nTAG_2\n70\n0\n"
			+ "0\nSEQEND\n8\n0\n"
			+ "0\nLINE\n8\n0\n10\n0.0\n20\n0.0\n30\n0.0\n11\n1.0\n21\n1.0\n31\n0.0\n");

		Assert.Empty(doc.ModelSpace.Entities.OfType<AttributeEntity>());
		Assert.Empty(doc.ModelSpace.Entities.OfType<Seqend>());
		Assert.Single(doc.ModelSpace.Entities.OfType<Line>());
		Insert insert = Assert.Single(doc.ModelSpace.Entities.OfType<Insert>());
		Assert.Equal(new[] { "TAG_1", "TAG_2" }, insert.Attributes.Select(a => a.Tag).ToArray());
		Assert.Equal(new[] { "FIRST VALUE", "SECOND VALUE" }, insert.Attributes.Select(a => a.Value).ToArray());
	}

	[Fact]
	public void SampleGetsTheObjectsOfNewerFormats()
	{
		CadDocument doc = DxfReader.Read(Path.Combine(TestVariables.SamplesFolder, "sample_AC1009_ascii.dxf"));

		Assert.Empty(doc.ModelSpace.Entities.OfType<AttributeEntity>());
		Assert.Empty(doc.ModelSpace.Entities.OfType<Seqend>());
		Assert.Contains(doc.Entities.OfType<Insert>(), i => i.Attributes.Count > 0);
		Assert.NotEmpty(doc.PaperSpace.Viewports);
		Assert.All(doc.PaperSpace.Viewports, v => Assert.NotNull(v.Scale));
		Assert.Equal(new[] { Layout.ModelLayoutName, Layout.PaperLayoutName }, doc.Layouts.Select(l => l.Name).OrderBy(n => n == Layout.PaperLayoutName).ToArray());
		Assert.True(doc.MLineStyles.ContainsKey(MLineStyle.DefaultName));
		Assert.True(doc.MLeaderStyles.ContainsKey(MultiLeaderStyle.DefaultName));
	}

	[Theory]
	[InlineData(ACadVersion.AC1015)]
	[InlineData(ACadVersion.AC1032)]
	public void SampleCanBeWrittenAsDwg(ACadVersion version)
	{
		CadDocument doc = DxfReader.Read(Path.Combine(TestVariables.SamplesFolder, "sample_AC1009_ascii.dxf"));
		int entities = doc.Entities.Count(e => e is not Shape);
		doc.Header.Version = version;

		MemoryStream stream = new MemoryStream();
		DwgWriter.Write(stream, doc);
		CadDocument read = DwgReader.Read(new MemoryStream(stream.ToArray()));

		//Shapes are written only with CadWriterConfiguration.WriteShapes
		Assert.Equal(entities, read.Entities.Count());
		Assert.Equal(doc.PaperSpace.Entities.Count(), read.PaperSpace.Entities.Count());
	}

	[Fact]
	public void LayoutForABlockRecordOfTheDocument()
	{
		CadDocument doc = new CadDocument();
		BlockRecord record = new BlockRecord("*Paper_Space7");
		doc.BlockRecords.Add(record);

		Layout layout = new Layout("Layout7");
		layout.AssociatedBlock = record;
		doc.Layouts.Add(layout);

		Assert.Same(record, doc.Layouts[layout.Name].AssociatedBlock);
		Assert.Same(layout, record.Layout);
	}
}
