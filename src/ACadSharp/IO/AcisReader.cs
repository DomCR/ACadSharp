using ACadSharp.Acis;
using ACadSharp.IO.Acis;
using System;
using System.IO;

namespace ACadSharp.IO;

public class AcisReader
{
	public AcisDocument ReadSab(MemoryStream sab)
	{
		throw new NotImplementedException();
	}

	public AcisDocument ReadSat(string sat)
	{
		if (string.IsNullOrWhiteSpace(sat))
		{
			throw new ArgumentException("SAT data is null or empty.", nameof(sat));
		}

		if (AcisEncryption.IsEncoded(sat))
		{
			sat = AcisEncryption.Decode(sat);
		}

		var reader = new SatStreamReader(sat);

		return this.read(reader);
	}

	private AcisDocument read(IAcisStreamReader reader)
	{
		AcisDocument document = new();
		reader.ReadHeader(document.Header);

		throw new NotImplementedException();
	}
}