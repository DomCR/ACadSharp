using ACadSharp.Acis;
using CSMath;
using CSUtilities.Converters;
using CSUtilities.IO;
using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace ACadSharp.IO.Acis;

internal class SabStreamReader : IAcisStreamReader
{
	private IAcisStreamReader _satTextReader;

	private StreamIO _stream;

	public SabStreamReader(MemoryStream sab)
	{
		this._stream = new StreamIO(sab);
		this._stream.EndianConverter = LittleEndianConverter.Instance;

		var signature = this._stream.ReadString(AcisFileToken.BinarySignatureLength, Encoding.ASCII);
		if (!signature.Equals(AcisFileToken.AcisBinarySignature, StringComparison.OrdinalIgnoreCase)
			&& !signature.Equals(AcisFileToken.AsmBinarySignature, StringComparison.OrdinalIgnoreCase))
		{
			throw new Exception($"Invalid signature '{signature}'");
		}
	}

	public double ReadDouble()
	{
		if (!this.isInSatTextFallback())
		{
			SabRecordType record = (SabRecordType)this._stream.ReadByte();
			if (SabRecordType.Double == record)
			{
				return this._stream.ReadDouble();
			}

			if (SabRecordType.SatTextEscape == record)
			{
				this.beginSatTextFallback();
			}
		}

		if (this.isInSatTextFallback())
		{
			return this._satTextReader.ReadDouble();
		}

		throw new Exception("Invalid record type.");
	}

	public int ReadEntityReferenceIndex()
	{
		throw new NotImplementedException();
	}

	public string ReadEntityType()
	{
		SabRecordType record = (SabRecordType)this._stream.ReadByte();
		if (SabRecordType.TypeName != record
			&& SabRecordType.TypeNameContinuation != record)
		{
			throw new Exception($"Invalid record type {record}.");
		}
		StringBuilder str = new StringBuilder();
		byte length = (byte)this._stream.ReadByte();
		str.Append(this._stream.ReadString(length, Encoding.ASCII));
		while (record == SabRecordType.TypeNameContinuation)
		{
			record = (SabRecordType)this._stream.ReadByte();
			length = (byte)this._stream.ReadByte();
			str.Append('-');
			str.Append(this._stream.ReadString(length, Encoding.ASCII));
		}
		return str.ToString();
	}

	public T ReadEnum<T>()
		where T : struct, Enum
	{
		if (!this.isInSatTextFallback())
		{
			SabRecordType record = (SabRecordType)this._stream.ReadByte();
			if (SabRecordType.Enum == record)
			{
				return (T)(object)this._stream.ReadByte();
			}
			if (SabRecordType.SatTextEscape == record)
			{
				this.beginSatTextFallback();
			}
		}

		if (this.isInSatTextFallback())
		{
			return this._satTextReader.ReadEnum<T>();
		}

		throw new Exception("Invalid record type.");
	}

	public bool ReadFlag(string trueToken, string falseToken)
	{
		if (!this.isInSatTextFallback())
		{
			SabRecordType record = (SabRecordType)this._stream.ReadByte();
			if (record == SabRecordType.BooleanTrue)
			{
				return true;
			}
			if (record == SabRecordType.BooleanFalse)
			{
				return false;
			}
			if (record == SabRecordType.SatTextEscape)
			{
				this.beginSatTextFallback();
			}
		}

		if (this.isInSatTextFallback())
		{
			return this._satTextReader.ReadFlag(trueToken, falseToken);
		}

		throw new Exception("Invalid record type.");
	}

	public void ReadHeader(AcisHeader header)
	{
		header.Version = this._stream.ReadInt();
		header.RecordCount = this._stream.ReadInt();
		header.EntityCount = this._stream.ReadInt();
		header.HasHistoryData = this._stream.ReadInt();

		if (header.Version >= 200)
		{
			header.ProductId = this.ReadString();
			header.AcisVersion = this.ReadString();
			if (DateTime.TryParse(this.ReadString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime date))
			{
				header.Date = date;
			}
			header.UnitScale = this.ReadDouble();
			header.AbsoluteResolution = this.ReadDouble();
			header.NormalResolution = this.ReadDouble();
		}
	}

	public int ReadInt32()
	{
		if (!this.isInSatTextFallback())
		{
			SabRecordType record = (SabRecordType)this._stream.ReadByte();
			if (SabRecordType.Int32 == record)
			{
				return this._stream.ReadInt();
			}
			if (SabRecordType.SatTextEscape == record)
			{
				this.beginSatTextFallback();
			}
		}

		if (this.isInSatTextFallback())
		{
			return this._satTextReader.ReadInt32();
		}

		throw new Exception("Invalid record type.");
	}

	public long ReadInt64()
	{
		if (!this.isInSatTextFallback())
		{
			SabRecordType record = (SabRecordType)this._stream.ReadByte();
			if (SabRecordType.Int64 == record)
			{
				return this._stream.ReadLong();
			}
			if (SabRecordType.SatTextEscape == record)
			{
				this.beginSatTextFallback();
			}
		}

		if (this.isInSatTextFallback())
		{
			return this._satTextReader.ReadInt64();
		}

		throw new Exception("Invalid record type.");
	}

	public bool ReadListTerminator()
	{
		throw new NotImplementedException();
	}

	public bool ReadListTerminator(out string token)
	{
		throw new NotImplementedException();
	}

	public string ReadString()
	{
		int length = 0;
		var recordType = (SabRecordType)this._stream.ReadByte();
		switch (recordType)
		{
			case SabRecordType.ShortString:
				length = this._stream.ReadByte();
				break;
			case SabRecordType.MediumString:
				length = this._stream.ReadShort();
				break;
			case SabRecordType.LongString:
			case SabRecordType.SatTextEscape:
				length = this._stream.ReadInt();
				break;
			default:
				throw new Exception($"Invalid record type {recordType}.");
		}

		byte[] buffer = this._stream.ReadBytes(length);
		return Encoding.ASCII.GetString(buffer, 0, buffer.Length);
	}

	public XYZ ReadXYZ()
	{
		double x = this.ReadDouble();
		double y = this.ReadDouble();
		double z = this.ReadDouble();
		return new XYZ(x, y, z);
	}

	protected void beginSatTextFallback()
	{
		int length = this._stream.ReadInt();

		if (length > this._stream.Length - this._stream.Position)
		{
			throw new EndOfStreamException(
				$"Expected {length} bytes of embedded SAT text.");
		}

		byte[] buffer = this._stream.ReadBytes(length);
		string text = Encoding.ASCII.GetString(buffer);
		this._satTextReader = new SatStreamReader(text);
	}

	protected void endSatTextFallback()
	{
		this._satTextReader = null;
	}

	protected bool isInSatTextFallback()
	{
		return this._satTextReader != null;
	}
}