using ACadSharp.IO;
using System.IO;
using Xunit;

namespace ACadSharp.Tests.IO.DWG;

public class DwgDimensionStyleTests
{
	[Fact]
	public void ReadR14DimensionStyleFlags()
	{
		var style = DwgReader.Read(Path.Combine(TestVariables.SamplesFolder, "sample_AC1014.dwg")).DimensionStyles["Standard"];

		Assert.True(style.TextInsideHorizontal);
		Assert.True(style.TextOutsideHorizontal);
		Assert.False(style.SuppressFirstExtensionLine);
		Assert.False(style.SuppressSecondExtensionLine);
	}
}
