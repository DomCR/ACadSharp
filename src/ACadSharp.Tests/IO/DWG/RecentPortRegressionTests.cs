using ACadSharp.Entities;
using ACadSharp.IO;
using ACadSharp.Objects;
using ACadSharp.Tables;
using CSMath;
using System;
using System.IO;
using System.Linq;
using Xunit;

namespace ACadSharp.Tests.IO.DWG;

public class RecentPortRegressionTests
{
	[Theory]
	[InlineData(0x3FFFF)]
	[InlineData(0x40000)]
	[InlineData(0x40001)]
	[InlineData(0x80041)]
	public void UpstreamAcDsPagingPreservesLargePayloads(int size)
	{
		var document = new CadDocument(); document.Header.Version = ACadVersion.AC1032;
		byte[] payload = Enumerable.Repeat((byte)'x', size).ToArray();
		var prefix = System.Text.Encoding.ASCII.GetBytes("ASM BinaryFile4\0");
		Array.Copy(prefix, payload, prefix.Length);
		var suffix = System.Text.Encoding.ASCII.GetBytes("End-of-ASM-data");
		Array.Copy(suffix, 0, payload, size - suffix.Length, suffix.Length);
		document.Entities.Add(new Region { AcisData = payload });
		document.Entities.Add(new Solid3D { AcisData = (byte[])payload.Clone() });
		var result = DwgRoundtrip.Roundtrip(document);
		Assert.Equal(2, result.Entities.Count);
		Assert.All(result.Entities.OfType<ModelerGeometry>(), entity => Assert.Equal(payload, entity.AcisData));
	}

	[Fact]
	public void UnsupportedProxyObjectWarnsAndIsOmitted()
	{
		var document = new CadDocument();
		var proxy = new ProxyObject { DxfClass = new ACadSharp.Classes.DxfClass { DxfName = "UNSUPPORTED_PROXY" } };
		document.RootDictionary.Add("PROXY", proxy);
		var notifications = new System.Collections.Generic.List<NotificationEventArgs>();
		var result = DwgRoundtrip.Roundtrip(document, (_, e) => notifications.Add(e));
		Assert.DoesNotContain(result.RootDictionary, obj => obj is ProxyObject);
		Assert.Contains(notifications, e => e.NotificationType == NotificationType.Warning
			&& e.Message.Contains("UNSUPPORTED_PROXY") && e.Message.Contains(proxy.Handle.ToString("X")));
	}

	[Theory]
	[InlineData(ACadVersion.AC1014)]
	[InlineData(ACadVersion.AC1015)]
	[InlineData(ACadVersion.AC1018)]
	[InlineData(ACadVersion.AC1021)]
	[InlineData(ACadVersion.AC1024)]
	[InlineData(ACadVersion.AC1027)]
	[InlineData(ACadVersion.AC1032)]
	public void ModelerExportPreservesSupportedPayloadsAndWarnsForDowngrades(ACadVersion version)
	{
		foreach (string signature in new[] { "ACIS", "ASM" })
		foreach (bool optIn in new[] { false, true })
		{
			byte[] payload = System.Text.Encoding.ASCII.GetBytes(signature + " BinaryFile\0body End-of-" + signature + "-data");
			var document = new CadDocument(); document.Header.Version = version;
			var geometry = new Region { AcisData = payload, Point = new XYZ(1, 2, 3) }; document.Entities.Add(geometry);
			var notifications = new System.Collections.Generic.List<NotificationEventArgs>();
			var result = DwgRoundtrip.Roundtrip(document, (_, e) => notifications.Add(e), new DwgWriterConfiguration { WriteLegacyAsmData = optIn });
			var actual = Assert.Single(result.Entities.OfType<Region>());
			bool supported = version >= ACadVersion.AC1018 && (signature == "ACIS" || version >= ACadVersion.AC1027 || optIn);
			if (supported) Assert.Equal(payload, actual.AcisData);
			else
			{
				Assert.True(actual.AcisData == null || actual.AcisData.Length == 0);
				Assert.Contains(notifications, e => e.NotificationType == NotificationType.Warning && e.Message.Contains("payload will be written empty"));
			}
			Assert.Same(payload, geometry.AcisData); Assert.Equal(geometry.Point, actual.Point);
		}
	}

	[Fact]
	public void PaletteApproximationFindsNearestConcreteColor()
	{
		Assert.Equal(1, Color.ApproxIndex(255, 0, 0));
		Assert.Equal(3, Color.ApproxIndex(0, 255, 0));
		Assert.Equal(5, Color.ApproxIndex(0, 0, 255));
		Assert.NotEqual(0, Color.ApproxIndex(0, 0, 0));
		for (int r = 0; r <= 255; r += 51)
		for (int g = 0; g <= 255; g += 51)
		for (int b = 0; b <= 255; b += 51)
		{
			int distance(int index)
			{
				var rgb = Color.GetIndexRGB((byte)index);
				return (r - rgb[0]) * (r - rgb[0]) + (g - rgb[1]) * (g - rgb[1]) + (b - rgb[2]) * (b - rgb[2]);
			}
			int actual = Color.ApproxIndex((byte)r, (byte)g, (byte)b);
			Assert.Equal(Enumerable.Range(1, 255).Min(distance), distance(actual));
		}
	}

	[Theory]
	[InlineData(ACadVersion.AC1014)]
	[InlineData(ACadVersion.AC1015)]
	[InlineData(ACadVersion.AC1018)]
	public void LegacyTextPreservesCharactersOutsideTheCodePage(ACadVersion version)
	{
		var document = new CadDocument(); document.Header.Version = version;
		const string value = "Grüße € 漢字 😀";
		document.Entities.Add(new TextEntity { Value = value });
		Assert.Equal(value, Assert.Single(DwgRoundtrip.Roundtrip(document).Entities.OfType<TextEntity>()).Value);
	}

	[Theory]
	[InlineData(ACadVersion.AC1021)]
	[InlineData(ACadVersion.AC1024)]
	[InlineData(ACadVersion.AC1032)]
	public void UnicodeExtendedDataDoesNotContainAnExtraTerminator(ACadVersion version)
	{
		var document = new CadDocument(); document.Header.Version = version;
		var app = new AppId("UNICODE_EED"); document.AppIds.Add(app);
		var line = new Line(); document.Entities.Add(line);
		line.ExtendedData.Add(app, new ACadSharp.XData.ExtendedData(new ACadSharp.XData.ExtendedDataRecord[] {
			new ACadSharp.XData.ExtendedDataString("漢字😀"), new ACadSharp.XData.ExtendedDataInteger32(1729) }));
		var actual = DwgRoundtrip.Roundtrip(document).GetCadObject<Line>(line.Handle).ExtendedData;
		Assert.True(actual.TryGet(app.Name, out var data));
		Assert.Equal("漢字😀", data.Records[0].RawValue);
		Assert.Equal(1729, data.Records[1].RawValue);
	}

	[Theory]
	[InlineData(ACadVersion.AC1015)]
	[InlineData(ACadVersion.AC1024)]
	[InlineData(ACadVersion.AC1032)]
	public void HeaderFlagsKeepTheirValues(ACadVersion version)
	{
		foreach (bool enabled in new[] { false, true })
		{
			var document = new CadDocument(); document.Header.Version = version;
			document.Header.EndCaps = 2; document.Header.JoinStyle = 1;
			document.Header.DisplayLineWeight = enabled; document.Header.XEdit = enabled;
			document.Header.ExtendedNames = enabled; document.Header.LoadOLEObject = enabled;
			var actual = DwgRoundtrip.Roundtrip(document).Header;
			Assert.Equal(2, actual.EndCaps); Assert.Equal(1, actual.JoinStyle);
			Assert.Equal(enabled, actual.DisplayLineWeight); Assert.Equal(enabled, actual.XEdit);
			Assert.Equal(enabled, actual.ExtendedNames); Assert.Equal(enabled, actual.LoadOLEObject);
		}
	}

	[Theory]
	[InlineData(ACadVersion.AC1015)]
	[InlineData(ACadVersion.AC1024)]
	[InlineData(ACadVersion.AC1032)]
	public void SymbolAndEntityMetadataSurviveDwg(ACadVersion version)
	{
		var document = new CadDocument(); document.Header.Version = version;
		var block = new BlockRecord("PREVIEW") { Preview = new byte[] { 1, 2, 3, 4 } };
		document.BlockRecords.Add(block);
		var outer = new BlockRecord("OUTER"); document.BlockRecords.Add(outer);
		outer.Entities.Add(new Insert(block)); document.Entities.Add(new Insert(outer));
		var layer = new Layer("FROZEN_IN_NEW_VIEWPORTS") { Flags = LayerFlags.FrozenNewViewports };
		document.Layers.Add(layer);
		var ole = new Ole2Frame { BinaryData = new byte[] { 1, 2, 3 }, IsPaperSpace = true, LockAspect = 1 };
		document.Entities.Add(ole);
		var actual = DwgRoundtrip.Roundtrip(document);
		Assert.Equal(block.Preview, actual.BlockRecords[block.Name].Preview);
		Assert.Equal(layer.Flags, actual.Layers[layer.Name].Flags);
		var actualOle = actual.GetCadObject<Ole2Frame>(ole.Handle);
		Assert.True(actualOle.IsPaperSpace); Assert.Equal(1, actualOle.LockAspect);
		Assert.Equal(ole.BinaryData, actualOle.BinaryData);
		Assert.Equal(block.Handle, Assert.Single(actual.BlockRecords[outer.Name].Entities.OfType<Insert>()).Block.Handle);
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void NamedCellStylesRoundtripDxfAndEmbedInDwg(bool binary)
	{
		var document = new CadDocument(); document.Header.Version = ACadVersion.AC1032;
		var tableStyle = new TableStyle("MAPPED"); document.TableStyles.Add(tableStyle);
		tableStyle.CreateExtendedDictionary();
		var map = new CellStyleMap(); tableStyle.XDictionary.Add("ACAD_CELLSTYLEMAP", map);
		var cellStyle = new TableStyle.CellStyle { Name = "Custom", Id = 101, HasData = true,
			TextHeight = 3.5, Scale = 2, Rotation = Math.PI / 3, ValueFormatString = "custom", TextStyle = document.TextStyles[TextStyle.DefaultName] };
		map.CellStyles.Add(cellStyle);
		using var stream = new MemoryStream();
		DxfWriter.Write(stream, document, binary, new DxfWriterConfiguration { CloseStream = false, WriteShapes = true });
		var result = DxfReader.Read(new MemoryStream(stream.ToArray()), new DxfReaderConfiguration { Failsafe = false });
		var actual = Assert.Single(result.TableStyles[tableStyle.Name].XDictionary.OfType<CellStyleMap>()).CellStyles.Single();
		Assert.Equal(cellStyle.Name, actual.Name); Assert.Equal(101, actual.Id);
		Assert.Equal(cellStyle.TextHeight, actual.TextHeight); Assert.Equal(cellStyle.Scale, actual.Scale);
		Assert.Equal(cellStyle.Rotation, actual.Rotation, 12); Assert.Equal(cellStyle.ValueFormatString, actual.ValueFormatString);
		Assert.Equal(cellStyle.TextStyle.Handle, actual.TextStyle.Handle);
		var clone = (CellStyleMap)map.Clone();
		Assert.NotSame(map.CellStyles[0], clone.CellStyles[0]); Assert.Same(clone, clone.CellStyles[0].Owner);
		var dwgStyle = DwgRoundtrip.Roundtrip(document).TableStyles[tableStyle.Name];
		Assert.Contains(dwgStyle.CellStyles, style => style.Id == 101 && style.Name == "Custom");
	}

	[Theory]
	[InlineData(ACadVersion.AC1018, false)]
	[InlineData(ACadVersion.AC1024, false)]
	[InlineData(ACadVersion.AC1032, true)]
	public void DxfTableCellsPreserveValuesAndBlockScale(ACadVersion version, bool binary)
	{
		var document = new CadDocument(); document.Header.Version = version;
		var cache = new BlockRecord("TABLE_CACHE"); document.BlockRecords.Add(cache);
		var table = new TableEntity(cache);
		table.Columns.Add(new TableEntity.Column { Width = 10 });
		var row = new TableEntity.Row { Height = 5 };
		var text = new TableEntity.Cell { Type = TableEntity.CellType.Text, Rotation = Math.PI / 3 };
		text.StyleOverride.OverrideFlags = (TableStyle.CellOverrideFlags)0x8001;
		var content = new TableEntity.CellContent(); content.CadValue.SetValue(new string('x', 600), CadValueType.String); text.Contents.Add(content);
		row.Cells.Add(text); table.Rows.Add(row);
		var block = new BlockRecord("CELL_BLOCK"); document.BlockRecords.Add(block);
		var blockRow = new TableEntity.Row { Height = 6 };
		var cell = new TableEntity.Cell { Type = TableEntity.CellType.Block, BlockScale = 2.5 };
		cell.Contents.Add(new TableEntity.CellContent { BlockRecord = block, ContentType = TableEntity.TableCellContentType.Block });
		blockRow.Cells.Add(cell); table.Rows.Add(blockRow);
		document.Entities.Add(table);
		using var stream = new MemoryStream();
		DxfWriter.Write(stream, document, binary, new DxfWriterConfiguration { CloseStream = false, WriteShapes = true });
		var result = DxfReader.Read(new MemoryStream(stream.ToArray()), new DxfReaderConfiguration { Failsafe = false });
		var actual = Assert.Single(result.Entities.OfType<TableEntity>());
		Assert.Equal(content.CadValue.Value, actual.GetCell(0, 0).Content.CadValue.Value);
		Assert.Equal(text.Rotation, actual.GetCell(0, 0).Rotation, 12);
		Assert.Equal(text.StyleOverride.OverrideFlags, actual.GetCell(0, 0).StyleOverride.OverrideFlags);
		Assert.Equal(cell.BlockScale, actual.GetCell(1, 0).BlockScale);
		Assert.Equal(block.Handle, ((BlockRecord)actual.GetCell(1, 0).Content.CadValue.Value).Handle);
	}
}
