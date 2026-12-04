using ACadSharp.Entities;
using ACadSharp.IO;
using System.IO;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace ACadSharp.Tests.IO.DWG;

public class DwgWriterSingleObjectTests : WriterSingleObjectTests
{
	public DwgWriterSingleObjectTests(ITestOutputHelper output) : base(output) { }

	[Theory()]
	[MemberData(nameof(Data))]
	public void WriteCasesAC1015(SingleCaseGenerator data)
	{
		this.writeDwgFile(data, ACadVersion.AC1015);
	}

	[Theory()]
	[MemberData(nameof(Data))]
	public void WriteCasesAC1018(SingleCaseGenerator data)
	{
		this.writeDwgFile(data, ACadVersion.AC1018);
	}

	[Theory()]
	[MemberData(nameof(Data))]
	public void WriteCasesAC1021(SingleCaseGenerator data)
	{
		this.writeDwgFile(data, ACadVersion.AC1021);
	}

	[Theory()]
	[MemberData(nameof(Data))]
	public void WriteCasesAC1024(SingleCaseGenerator data)
	{
		this.writeDwgFile(data, ACadVersion.AC1024);
	}

	[Theory()]
	[MemberData(nameof(Data))]
	public void WriteCasesAC1027(SingleCaseGenerator data)
	{
		this.writeDwgFile(data, ACadVersion.AC1027);
	}

	[Theory()]
	[MemberData(nameof(Data))]
	public void WriteCasesAC1032(SingleCaseGenerator data)
	{
		this.writeDwgFile(data, ACadVersion.AC1032);
	}

	[Fact]
	public void ReadMTextPreservesAutoHeightColumnCount()
	{
		CadDocument document = new CadDocument(ACadVersion.AC1032);
		MText text = new MText
		{
			Value = "Dynamic columns",
			IsAnnotative = false
		};
		text.ColumnData.ColumnType = ColumnType.DynamicColumns;
		text.ColumnData.AutoHeight = true;
		text.ColumnData.Width = 80;
		text.ColumnData.Gutter = 12;
		// The writer takes the count from this list but omits the heights for auto-height columns.
		text.ColumnData.Heights.AddRange(new[] { 20d, 30d, 40d });
		document.Entities.Add(text);

		for (int pass = 0; pass < 2; pass++)
		{
			using MemoryStream output = new MemoryStream();
			DwgWriter.Write(output, document);

			using MemoryStream input = new MemoryStream(output.ToArray());
			document = DwgReader.Read(input);
			MText written = Assert.Single(document.Entities.OfType<MText>());
			Assert.Equal(ColumnType.DynamicColumns, written.ColumnData.ColumnType);
			Assert.True(written.ColumnData.AutoHeight);
			Assert.Empty(written.ColumnData.Heights);
			Assert.Equal(3, written.ColumnData.ColumnCount);
		}
	}

	protected virtual void writeDwgFile(SingleCaseGenerator data, ACadVersion version)
	{
		Assert.True(data.HasExecuted, $"The writer has failed during it's execution.");

		string path = this.getPath(data.Name, "dwg", version);
		data.Document.Header.Version = version;

		DwgWriterConfiguration configuration = new DwgWriterConfiguration()
		{
			WriteXRecords = true,
		};

		if (TestVariables.SaveOutputInStream)
		{
			MemoryStream ms = new MemoryStream();
			DwgWriter.Write(ms, data.Document, configuration, notification: this.onNotification);
			data.Stream = new MemoryStream(ms.ToArray());
		}
		else
		{
			DwgWriter.Write(path, data.Document, configuration, this.onNotification);
		}

		if (TestVariables.SelfCheckOutput)
		{
			this._output.WriteLine("--- starting read ---");

			DwgReaderConfiguration readConfiguration = new DwgReaderConfiguration()
			{
				IgnoreProxyGraphics = false
			};

			CadDocument doc = null;
			if (TestVariables.SaveOutputInStream)
			{
				doc = DwgReader.Read(data.Stream, readConfiguration, this.onNotification);
			}
			else
			{
				doc = DwgReader.Read(path, readConfiguration, this.onNotification);
			}

			data.Format = CadFileFormat.DWG;
			data.AssertRoundtrip?.Invoke(doc);
		}
	}
}