using ACadSharp.IO;
using System;
using System.Collections.Generic;
using System.IO;
using Xunit;

namespace ACadSharp.Tests.IO.DWG;

public class DwgCurrentEntityLineWeightTests
{
	public static IEnumerable<object[]> LineWeights()
	{
		foreach (LineWeightType weight in Enum.GetValues(typeof(LineWeightType)))
		{
			if (weight != LineWeightType.ByDIPs)
			{
				yield return new object[] { weight, false };
				yield return new object[] { weight, true };
			}
		}
	}

	[Theory]
	[MemberData(nameof(LineWeights))]
	public void CurrentEntityLineWeightRoundTrip(LineWeightType weight, bool displayLineWeight)
	{
		CadDocument document = new CadDocument();
		document.Header.Version = ACadVersion.AC1032;
		document.Header.CurrentEntityLineWeight = weight;
		document.Header.DisplayLineWeight = displayLineWeight;

		MemoryStream stream = new MemoryStream();
		using (var writer = new DwgWriter(stream, document))
		{
			writer.Write();
		}

		using (var reader = new DwgReader(new MemoryStream(stream.ToArray())))
		{
			Assert.Equal(weight, reader.ReadHeader().CurrentEntityLineWeight);
		}
	}
}
