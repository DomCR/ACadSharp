using ACadSharp.Entities;
using ACadSharp.IO;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace ACadSharp.Tests.IO.DXF;

public class DxfTableCellTests
{
	public static TheoryData<ACadVersion> Versions { get; } = new()
	{
		ACadVersion.AC1024,
		ACadVersion.AC1027,
		ACadVersion.AC1032,
	};

	[Theory]
	[MemberData(nameof(Versions))]
	public void TableCellTextsSurviveDxfRoundtrip(ACadVersion version)
	{
		string path = Path.Combine(TestVariables.SamplesFolder, "sample_AC1032.dwg");
		CadDocument doc = DwgReader.Read(path);
		List<TableEntity> tables = doc.Entities.OfType<TableEntity>().ToList();
		Assert.NotEmpty(tables);

		doc.Header.Version = version;
		MemoryStream stream = new MemoryStream();
		DxfWriter.Write(stream, doc, false);
		CadDocument result = DxfReader.Read(new MemoryStream(stream.ToArray()));

		foreach (TableEntity table in tables)
		{
			TableEntity read = result.GetCadObject<TableEntity>(table.Handle);
			Assert.NotNull(read);

			List<string> expected = texts(table);
			Assert.NotEmpty(expected);
			Assert.Equal(expected, texts(read));
		}
	}

	private static List<string> texts(TableEntity table)
	{
		return table.Rows
			.SelectMany(r => r.Cells)
			.SelectMany(c => c.Contents)
			.Where(c => c.ContentType == TableEntity.TableCellContentType.Value)
			.Select(c => c.CadValue.Value?.ToString() ?? string.Empty)
			.Where(t => t.Length > 0)
			.ToList();
	}
}
