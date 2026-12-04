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
	[InlineData(ACadVersion.AC1018)]
	[InlineData(ACadVersion.AC1032)]
	public void WriteLineTypeRejectsTextAreaOverflow(ACadVersion version)
	{
		CadDocument document = new CadDocument(version);
		document.Header.CodePage = "ANSI_1252";
		LineType lineType = new LineType("text-pattern");
		LineType.Segment first = new LineType.Segment
		{
			Length = -3,
			IsText = true,
			Style = document.TextStyles[TextStyle.DefaultName],
			Text = new string('A', 253)
		};
		lineType.AddSegment(first);
		lineType.AddSegment(new LineType.Segment { Length = -3, IsText = true, Style = first.Style, Text = "B" });
		document.LineTypes.Add(lineType);

		using MemoryStream atLimit = new MemoryStream();
		DwgWriter.Write(atLimit, document);
		using MemoryStream input = new MemoryStream(atLimit.ToArray());
		var segments = DwgReader.Read(input).LineTypes[lineType.Name].Segments.ToArray();
		Assert.Equal(first.Text, segments[0].Text);
		Assert.Equal("B", segments[1].Text);

		first.Text += "A";
		using MemoryStream overLimit = new MemoryStream();
		var exception = Assert.Throws<InvalidOperationException>(() => DwgWriter.Write(overLimit, document));
		Assert.Contains(lineType.Name, exception.Message);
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