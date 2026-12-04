using ACadSharp.Entities;
using ACadSharp.Tests.TestModels;
using Xunit;
using Xunit.Abstractions;

namespace ACadSharp.Tests.IO;

public class ViewportTests : IOTestsBase
{
	public ViewportTests(ITestOutputHelper output) : base(output)
	{
	}

	[Theory]
	[MemberData(nameof(DwgFilePaths))]
	[MemberData(nameof(DxfAsciiFiles))]
	public void ScaleInViewport(FileModel test)
	{
		CadDocument doc = this.readDocument(test);

		if (doc.Header.Version < ACadVersion.AC1012)
		{
			//Older versions do not have annotation scales
			return;
		}

		ACadSharp.Tables.BlockRecord paper = doc.PaperSpace;
		foreach (Viewport v in paper.Viewports)
		{
			Assert.NotNull(v.Scale);
		}
	}
}
