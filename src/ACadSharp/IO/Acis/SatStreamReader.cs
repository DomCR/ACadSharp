using ACadSharp.Acis;
using CSUtilities.Converters;
using CSUtilities.IO;
using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace ACadSharp.IO.Acis;

internal interface IAcisStreamReader
{
	double ReadDouble();

	string ReadEntityType();

	void ReadHeader(AcisHeader header);

	int ReadInt32();

	string ReadString();
}

internal class SabStreamReader : IAcisStreamReader
{
	private IAcisStreamReader _satTextReader;

	private StreamIO _stream;

	public SabStreamReader(MemoryStream sab)
	{
		this._stream = new StreamIO(sab);
		this._stream.EndianConverter = LittleEndianConverter.Instance;

		var signature = this._stream.ReadString(AcisTokens.BinarySignatureLength, Encoding.ASCII);
		if(!signature.Equals(AcisTokens.AcisBinarySignature, StringComparison.OrdinalIgnoreCase)
			&& !signature.Equals(AcisTokens.AsmBinarySignature, StringComparison.OrdinalIgnoreCase))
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
			long position = this._stream.Position;
			record = (SabRecordType)this._stream.ReadByte();
			length = (byte)this._stream.ReadByte();
			str.Append('-');
			str.Append(this._stream.ReadString(length, Encoding.ASCII));
		}
		return str.ToString();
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

internal class SatStreamReader : IAcisStreamReader
{
	private readonly string _text;

	private int _position;

	public SatStreamReader(string text)
	{
		this._text = text ?? throw new ArgumentNullException(nameof(text));
		this._position = 0;
		this.skipWhiteSpace();
	}

	public double ReadDouble()
	{
		var token = this.readToken();
		return double.Parse(token, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture);
	}

	public string ReadEntityType()
	{
		return this.readToken();
	}

	public void ReadHeader(AcisHeader header)
	{
		header.Version = this.ReadInt32();
		header.RecordCount = this.ReadInt32();
		header.EntityCount = this.ReadInt32();
		header.HasHistoryData = this.ReadInt32();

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
		string token = this.readToken();
		return int.Parse(token, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
	}

	public string ReadString()
	{
		var length = this.ReadInt32();
		if (length >= 0 && this._position + length <= this._text.Length)
		{
			string result = this._text.Substring(this._position, length);
			this._position += length;
			this.skipWhiteSpace();
			return result;
		}
		return null;
	}

	private string readToken()
	{
		if (this._position < this._text.Length)
		{
			int index = this._position++;
			while (this._position < this._text.Length
				&& !char.IsWhiteSpace(this._text[this._position])
				&& this._text[this._position] != '#')
			{
				this._position++;
			}

			string result = this._text.Substring(index, this._position - index);
			this.skipWhiteSpace();
			return result;
		}
		return null;
	}

	private bool skipWhiteSpace()
	{
		while (this._position < this._text.Length
			&& char.IsWhiteSpace(this._text[this._position]))
		{
			this._position++;
		}

		return this._position < this._text.Length;
	}
}

public enum SabRecordType : byte
{
	HistoryId = 0,

	Reserved1 = 1,

	Reserved2 = 2,

	Reserved3 = 3,

	Int32 = 4,

	Reserved5 = 5,

	Double = 6,

	ShortString = 7,

	MediumString = 8,

	LongString = 9,

	BooleanTrue = 10,

	BooleanFalse = 11,

	EntityReference = 12,

	TypeName = 13,

	TypeNameContinuation = 14,

	OpenBrace = 15,

	CloseBrace = 16,

	Terminator = 17,

	SatTextEscape = 18,

	Point3D = 19,

	Vector3D = 20,

	Enum = 21
}