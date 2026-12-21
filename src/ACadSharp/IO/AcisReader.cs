using ACadSharp.Acis;
using ACadSharp.IO.Acis;
using System;
using System.IO;
using System.Text;

namespace ACadSharp.IO;

internal class AcisTokens
{
	public const string EndOfAcisData = "End-of-ACIS-data";

	public const string EndOfAsmData = "End-of-ASM-data";

	public const string AcisBinarySignature = "ACIS BinaryFile";

	public const string AsmBinarySignature ="ASM BinaryFile4";

	public const int BinarySignatureLength = 15;

}

public class AcisReader
{
	public AcisDocument ReadSab(MemoryStream sab)
	{
		if(sab == null || sab.Length == 0)
		{
			throw new ArgumentException("SAB data is null or empty.", nameof(sab));
		}

		var reader = new SabStreamReader(sab);
		return this.read(reader);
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

		while (this.tryReadEntity(reader, out AcisEntity entity))
		{
		}

		return document;
	}

	private bool tryReadEntity(IAcisStreamReader reader, out AcisEntity entity)
	{
		string text = reader.ReadEntityType();

		switch (text.ToLower())
		{
			default:
				throw new NotImplementedException($"Acis Entity '{text}' is not implemented.");
		}

		entity = null;
		throw new NotImplementedException();
	}
}