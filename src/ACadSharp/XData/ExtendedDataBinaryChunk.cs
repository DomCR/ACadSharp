namespace ACadSharp.XData;

/// <summary>
/// Represents a binary data chunk in an extended data record.
/// </summary>
public class ExtendedDataBinaryChunk : ExtendedDataRecord<byte[]>
{
	public ExtendedDataBinaryChunk(byte[] chunk) : base(DxfCode.ExtendedDataBinaryChunk, chunk)
	{
	}

	/// <inheritdoc/>
	public override ExtendedDataRecord Clone()
	{
		var clone = (ExtendedDataBinaryChunk)base.Clone();
		clone._value = ((byte[])this._value).Clone();
		return clone;
	}
}