using ACadSharp.Entities;
using ACadSharp.IO;
using ACadSharp.Objects;
using ACadSharp.Tables;
using ACadSharp.XData;
using CSUtilities.Text;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;

namespace ACadSharp.Tests.IO;

public class TextEncodingTests
{
	//U+0416 (Cyrillic capital Zhe) is not in Windows-1252, the code page of a new document
	private const string _text = "A\u0416B";

	[Fact]
	public void CodePageLookupDoesNotDependOnCulture()
	{
		CultureInfo culture = CultureInfo.CurrentCulture;
		try
		{
			//"ANSI_1252".ToLower() is "ans\u0131_1252" (dotless i) in Turkish
			CultureInfo.CurrentCulture = new CultureInfo("tr-TR");

			Assert.Equal(CodePage.Windows1252, CadUtils.GetCodePage("ANSI_1252"));
			Assert.Equal(CodePage.Windows1252, CadUtils.GetCodePage("ansi_1252"));
		}
		finally
		{
			CultureInfo.CurrentCulture = culture;
		}
	}

	[Theory]
	[InlineData(ACadVersion.AC1015)]
	[InlineData(ACadVersion.AC1018)]
	public void DxfTextOutsideTheCodePageIsWrittenAsEscape(ACadVersion version)
	{
		CadDocument doc = new CadDocument(version);
		doc.Entities.Add(new TextEntity { Value = _text });

		MemoryStream stream = new MemoryStream();
		using (DxfWriter writer = new DxfWriter(stream, doc, false))
		{
			writer.Write();
		}
		byte[] bytes = stream.ToArray();

		Assert.Contains("A\\U+0416B", Encoding.ASCII.GetString(bytes));

		CadDocument read = DxfReader.Read(new MemoryStream(bytes));
		Assert.Equal(_text, read.Entities.OfType<TextEntity>().Single().Value);
	}

	[Theory]
	[InlineData(ACadVersion.AC1015)]
	[InlineData(ACadVersion.AC1018)]
	public void DwgTextOutsideTheCodePageRoundtrip(ACadVersion version)
	{
		CadDocument doc = new CadDocument(version);
		doc.Layers.Add(new Layer("LAYER_" + _text));
		doc.AppIds.Add(new AppId("TEXT_APP"));

		TextEntity text = new TextEntity { Value = _text };
		text.ExtendedData.Add("TEXT_APP", new ExtendedData(new ExtendedDataRecord[]
		{
			new ExtendedDataString(_text),
			new ExtendedDataInteger16(7),
		}));
		doc.Entities.Add(text);

		XRecord xrecord = new XRecord("TEXT_XRECORD");
		xrecord.CreateEntry(1, _text);
		xrecord.CreateEntry(70, (short)5);
		doc.RootDictionary.Add(xrecord);

		CadDocument read = roundtrip(doc);

		Assert.True(read.Layers.Contains("LAYER_" + _text));
		TextEntity readText = read.Entities.OfType<TextEntity>().Single();
		Assert.Equal(_text, readText.Value);
		ExtendedDataRecord[] records = readText.ExtendedData.Get("TEXT_APP").Records.ToArray();
		Assert.Equal(_text, ((ExtendedDataString)records[0]).Value);
		Assert.Equal((short)7, ((ExtendedDataInteger16)records[1]).Value);
		Assert.True(read.RootDictionary.TryGetEntry("TEXT_XRECORD", out XRecord readXRecord));
		Assert.Equal(new object[] { _text, (short)5 }, readXRecord.Entries.Select(e => e.Value).ToArray());
	}

	[Theory]
	[InlineData(ACadVersion.AC1015)]
	[InlineData(ACadVersion.AC1018)]
	public void ExtendedDataStringIsCutTo255BytesBeforeR2007(ACadVersion version)
	{
		CadDocument doc = new CadDocument(version);
		doc.AppIds.Add(new AppId("LONG_APP"));
		Line line = new Line();
		//250 letters, then escapes of 7 bytes: a cut at 255 bytes would split the first one
		string value = new string('x', 250) + "\u0416\u0416";
		line.ExtendedData.Add("LONG_APP", new ExtendedData(new ExtendedDataRecord[]
		{
			new ExtendedDataString(value),
			new ExtendedDataInteger16(7),
		}));
		doc.Entities.Add(line);

		ExtendedDataRecord[] records = roundtrip(doc).Entities.OfType<Line>().Single()
			.ExtendedData.Get("LONG_APP").Records.ToArray();

		Assert.Equal(new string('x', 250), ((ExtendedDataString)records[0]).Value);
		Assert.Equal((short)7, ((ExtendedDataInteger16)records[1]).Value);
	}

	private static CadDocument roundtrip(CadDocument doc)
	{
		MemoryStream stream = new MemoryStream();
		DwgWriter.Write(stream, doc);
		return DwgReader.Read(new MemoryStream(stream.ToArray()));
	}
}
