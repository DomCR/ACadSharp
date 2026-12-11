using ACadSharp.IO;
using ACadSharp.Tables;
using System;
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
	public void WriteCasesAC1014(SingleCaseGenerator data)
	{
		this.writeDwgFile(data, ACadVersion.AC1014);
	}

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

	[Theory]
	[InlineData(ACadVersion.AC1014)]
	[InlineData(ACadVersion.AC1015)]
	[InlineData(ACadVersion.AC1018)]
	[InlineData(ACadVersion.AC1021)]
	[InlineData(ACadVersion.AC1024)]
	[InlineData(ACadVersion.AC1027)]
	[InlineData(ACadVersion.AC1032)]
	public void WriteLineTypeRejectsTextAreaOverflow(ACadVersion version)
	{
		var data = SingleCaseGenerator.LineTypeTextAtLimit(version);
		data.Document.Header.Version = version;
		LineType lineType = data.Document.LineTypes["text-pattern"];
		lineType.Segments.First().Text += "A";
		using MemoryStream overLimit = new MemoryStream();
		var exception = Assert.Throws<InvalidOperationException>(() => DwgWriter.Write(overLimit, data.Document));
		Assert.Contains(lineType.Name, exception.Message);
	}

	[Theory]
	[InlineData(ACadVersion.AC1014)]
	[InlineData(ACadVersion.AC1015)]
	[InlineData(ACadVersion.AC1018)]
	[InlineData(ACadVersion.AC1021)]
	[InlineData(ACadVersion.AC1024)]
	[InlineData(ACadVersion.AC1027)]
	[InlineData(ACadVersion.AC1032)]
	public void WriteLineTypeTextAtLimit(ACadVersion version)
	{
		this.writeDwgFile(SingleCaseGenerator.LineTypeTextAtLimit(version), version);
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