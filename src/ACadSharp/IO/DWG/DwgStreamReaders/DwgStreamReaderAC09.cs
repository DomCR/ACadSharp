using System.IO;

namespace ACadSharp.IO.DWG.DwgStreamReaders;

/// <summary>
/// Reader for the drawings older than R13, the data is byte aligned and read with the raw methods.
/// </summary>
internal class DwgStreamReaderAC09 : DwgStreamReaderBase
{
	public DwgStreamReaderAC09(Stream stream, bool resetPosition) : base(stream, resetPosition) { }

	/// <inheritdoc/>
	/// <remarks>
	/// The text is preceded by its length as a raw short.
	/// </remarks>
	public override string ReadVariableText()
	{
		short length = this.ReadShort();
		if (length <= 0)
		{
			return string.Empty;
		}

		return this.ReadString(length, this.Encoding).Replace("\0", "");
	}
}
