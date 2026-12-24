using ACadSharp.Entities;
using ACadSharp.IO;
using ACadSharp.IO.DWG;
using ACadSharp.IO.Templates;
using ACadSharp.Objects;
using ACadSharp.Tables;
using ACadSharp.XData;
using System.IO;
using System.Linq;
using Xunit;

namespace ACadSharp.Tests.IO.DWG;

public class DwgDictionaryRoundTripTests
{
	[Fact]
	public void HeaderSelectsNamedObjectsDictionaryWhenMultipleOwnersAreZero()
	{
		var doc = new CadDocument(false);
		var builder = new DwgDocumentBuilder(ACadVersion.AC1018, doc, new DwgReaderConfiguration());
		var group = new CadDictionaryTemplate(new CadDictionary { Handle = 102 }) { OwnerHandle = 0 };
		var root = new CadDictionaryTemplate(new CadDictionary { Handle = 101 }) { OwnerHandle = 0 };
		builder.HeaderHandles.DICTIONARY_NAMED_OBJECTS = root.CadObject.Handle;
		builder.AddTemplate(group);
		builder.AddTemplate(root);

		group.Build(builder);
		root.Build(builder);

		Assert.Same(root.CadObject, doc.RootDictionary);
	}

	[Theory]
	[InlineData(ACadVersion.AC1014)]
	[InlineData(ACadVersion.AC1018)]
	[InlineData(ACadVersion.AC1027)]
	[InlineData(ACadVersion.AC1032)]
	public void CurrentMultilineStyleKeepsItsLinetypes(ACadVersion version)
	{
		var doc = new CadDocument(version);
		var custom = new LineType("CUSTOM");
		doc.LineTypes.Add(custom);
		var style = new MLineStyle("TEST_STYLE");
		style.AddElement(new MLineStyle.Element { Offset = 1, LineType = LineType.ByLayer });
		style.AddElement(new MLineStyle.Element { Offset = 0, LineType = LineType.ByBlock });
		style.AddElement(new MLineStyle.Element { Offset = -1, LineType = custom });
		doc.MLineStyles.Add(style);
		doc.Header.CurrentMLineStyleName = style.Name;

		var result = roundTrip(doc);
		var current = result.Header.CurrentMLineStyle;
		Assert.Equal(style.Name, current.Name);
		var elements = current.Elements.OrderByDescending(e => e.Offset).ToArray();
		Assert.Equal(3, elements.Length);
		Assert.Same(result.LineTypes.ByLayer, elements[0].LineType);
		Assert.Same(result.LineTypes.ByBlock, elements[1].LineType);
		Assert.Same(result.LineTypes[custom.Name], elements[2].LineType);
	}

	[Theory]
	[InlineData(ACadVersion.AC1014)]
	[InlineData(ACadVersion.AC1015)]
	[InlineData(ACadVersion.AC1018)]
	[InlineData(ACadVersion.AC1027)]
	[InlineData(ACadVersion.AC1032)]
	public void MultibyteTextPreservesSubsequentRecordsAndReferences(ACadVersion version)
	{
		var doc = new CadDocument(version);
		doc.Header.CodePage = "gb2312";
		const string label = "文本-A1";
		var point = new Point();
		var data = new ExtendedData();
		data.Records.Add(new ExtendedDataString(label));
		data.Records.Add(new ExtendedDataInteger16(42));
		point.ExtendedData.Add(new AppId("TEST_APP"), data);
		doc.Entities.Add(point);
		var record = new XRecord("TEST_RECORD");
		doc.RootDictionary.Add(record);
		record.CreateEntry(1, label);
		record.CreateEntry(70, (short)123);
		record.CreateEntry(340, point);

		var result = roundTrip(doc);
		var entity = Assert.Single(result.Entities.OfType<Point>());
		var records = entity.ExtendedData.Single(d => d.Key.Name == "TEST_APP").Value.Records;
		Assert.Equal(label, Assert.IsType<ExtendedDataString>(records.First()).Value);
		Assert.Equal(42, Assert.IsType<ExtendedDataInteger16>(records.Last()).Value);
		var entries = result.RootDictionary.GetEntry<XRecord>(record.Name).Entries.ToArray();
		Assert.Equal(3, entries.Length);
		Assert.Equal(label, entries[0].Value);
		Assert.Equal((short)123, entries[1].Value);
		Assert.Same(entity, entries[2].GetReference());
	}

	[Fact]
	public void ExtendedStringsKeepExplicitNullCharacters()
	{
		var doc = new CadDocument(ACadVersion.AC1027);
		var record = new XRecord("STRINGS");
		doc.RootDictionary.Add(record);
		record.CreateEntry(1, "a\0b\0");

		var result = roundTrip(doc);
		var entry = Assert.Single(result.RootDictionary.GetEntry<XRecord>(record.Name).Entries);
		Assert.Equal("a\0b\0", entry.Value);
	}

	[Theory]
	[InlineData(ACadVersion.AC1024)]
	[InlineData(ACadVersion.AC1027)]
	public void VisualStyleKeepsFractionalBrightnessAndFlags(ACadVersion version)
	{
		var doc = new CadDocument(version);
		var style = new VisualStyle("DIM_TEST") { Brightness = -37.5, InternalUseOnlyFlag = true };
		doc.RootDictionary.Add(style);

		var result = roundTrip(doc);
		var saved = result.RootDictionary.GetEntry<VisualStyle>(style.Name);
		Assert.Equal(style.Brightness, saved.Brightness);
		Assert.True(saved.InternalUseOnlyFlag);
	}

	[Fact]
	public void CellStyleMapKeepsNamesAndOwners()
	{
		var doc = new CadDocument(ACadVersion.AC1027);
		var map = new CellStyleMap { Name = "TEST_MAP" };
		map.Styles.Add(TableStyle.CellStyle.DefaultDataCellStyle);
		map.Styles.Add(TableStyle.CellStyle.DefaultHeaderCellStyle);
		doc.RootDictionary.Add(map);

		var result = roundTrip(doc);
		var saved = result.RootDictionary.GetEntry<CellStyleMap>(map.Name);
		Assert.Equal(map.Styles.Select(s => s.Name), saved.Styles.Select(s => s.Name));
		Assert.All(saved.Styles, item => Assert.Same(saved, item.Owner));
	}

	private static CadDocument roundTrip(CadDocument doc)
	{
		using var stream = new MemoryStream();
		DwgWriter.Write(stream, doc);
		using var input = new MemoryStream(stream.ToArray());
		return DwgReader.Read(input);
	}
}
