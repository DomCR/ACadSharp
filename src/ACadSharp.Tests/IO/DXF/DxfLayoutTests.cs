using ACadSharp.IO;
using System.IO;
using System.Text;
using Xunit;

namespace ACadSharp.Tests.IO.DXF;

public class DxfLayoutTests
{
	[Fact]
	public void ReadLayoutWithoutOwner()
	{
		var path = Path.Combine(TestVariables.SamplesFolder, "sample_AC1024_ascii.dxf");
		using var stream = new MemoryStream();
		using (var writer = new StreamWriter(stream, new UTF8Encoding(false), 1024, true))
		using (var reader = File.OpenText(path))
		{
			string type = null;
			bool inGroup = false;
			bool inLayout = false;
			while (reader.ReadLine() is string code)
			{
				string value = reader.ReadLine();
				switch (code.Trim())
				{
					case "0":
						type = value;
						inLayout = false;
						break;
					case "102":
						inGroup = value.StartsWith("{");
						break;
					case "100" when value == "AcDbLayout":
						inLayout = true;
						break;
					case "330" when type == "LAYOUT" && !inGroup && !inLayout:
					case "340" when type == "BLOCK_RECORD":
						continue;
				}
				writer.WriteLine(code);
				writer.WriteLine(value);
			}
		}

		stream.Position = 0;
		var layouts = DxfReader.Read(stream).Layouts;
		Assert.Equal("*Model_Space", layouts["Model"].AssociatedBlock?.Name);
		Assert.Equal("*Paper_Space", layouts["MyLayout"].AssociatedBlock?.Name);
		Assert.Equal("*Paper_Space0", layouts["Layout1"].AssociatedBlock?.Name);
		Assert.Equal("*Paper_Space1", layouts["Layout2"].AssociatedBlock?.Name);
	}
}
