using ACadSharp.IO;
using System.IO;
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
	[InlineData(ACadVersion.AC1015, false, false)]
	[InlineData(ACadVersion.AC1015, false, true)]
	[InlineData(ACadVersion.AC1015, true, false)]
	[InlineData(ACadVersion.AC1015, true, true)]
	[InlineData(ACadVersion.AC1018, false, false)]
	[InlineData(ACadVersion.AC1018, false, true)]
	[InlineData(ACadVersion.AC1018, true, false)]
	[InlineData(ACadVersion.AC1018, true, true)]
	[InlineData(ACadVersion.AC1021, false, false)]
	[InlineData(ACadVersion.AC1021, false, true)]
	[InlineData(ACadVersion.AC1021, true, false)]
	[InlineData(ACadVersion.AC1021, true, true)]
	[InlineData(ACadVersion.AC1024, false, false)]
	[InlineData(ACadVersion.AC1024, false, true)]
	[InlineData(ACadVersion.AC1024, true, false)]
	[InlineData(ACadVersion.AC1024, true, true)]
	[InlineData(ACadVersion.AC1027, false, false)]
	[InlineData(ACadVersion.AC1027, false, true)]
	[InlineData(ACadVersion.AC1027, true, false)]
	[InlineData(ACadVersion.AC1027, true, true)]
	[InlineData(ACadVersion.AC1032, false, false)]
	[InlineData(ACadVersion.AC1032, false, true)]
	[InlineData(ACadVersion.AC1032, true, false)]
	[InlineData(ACadVersion.AC1032, true, true)]
	public void DisplayLineWeightRoundTripTest(ACadVersion version, bool display, bool otherFlags)
	{
		this.writeDwgFile(SingleCaseGenerator.DisplayLineWeight(display, otherFlags), version);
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