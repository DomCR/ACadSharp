using ACadSharp.Acis;
using CSMath;
using CSUtilities.Extensions;
using System;
using System.Globalization;

namespace ACadSharp.IO.Acis;

internal class SatStreamReader : IAcisStreamReader
{
	private readonly string _text;

	private int _position;

	private int _version = -1;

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

	public int ReadEntityReferenceIndex()
	{
		if (this._version < AcisFileToken.Version700)
		{
			var token = this.readToken();
			if (token.StartsWith("$"))
			{
				token = token.Substring(1);
			}
			return int.Parse(token, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
		}

		return this.ReadInt32();
	}

	public string ReadEntityType()
	{
		return this.readToken();
	}

	public T ReadEnum<T>()
		where T : struct, Enum
	{
		string token = this.readToken();

		if (int.TryParse(token, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int result))
		{
			return (T)(object)result;
		}

		if (token.TryParse<T>(out T enumResult))
		{
			return enumResult;
		}

		throw new Exception($"Invalid enum token '{token}'.");
	}

	public bool ReadFlag(string trueToken, string falseToken)
	{
		string token = this.readToken();
		if (string.Equals(token, trueToken, StringComparison.OrdinalIgnoreCase))
		{
			return true;
		}
		if (string.Equals(token, falseToken, StringComparison.OrdinalIgnoreCase))
		{
			return false;
		}
		if (string.Equals(token, "1", StringComparison.OrdinalIgnoreCase))
		{
			return true;
		}
		if (string.Equals(token, "0", StringComparison.OrdinalIgnoreCase))
		{
			return false;
		}
		throw new Exception($"Invalid flag token '{token}', expected '{trueToken}' or '{falseToken}'.");
	}

	public void ReadHeader(AcisHeader header)
	{
		header.Version = this.ReadInt32();
		_version = header.Version;
		header.RecordCount = this.ReadInt32();
		header.EntityCount = this.ReadInt32();
		header.HasHistoryData = this.ReadInt32();

		if (header.Version >= AcisFileToken.Version200)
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

	public long ReadInt64()
	{
		string token = this.readToken();
		return long.Parse(token, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
	}

	public bool ReadListTerminator()
	{
		return this.ReadListTerminator(out _);
	}

	public bool ReadListTerminator(out string token)
	{
		token = this.readToken();
		if (token.Length == 1 && token[0] == '#')
		{
			return true;
		}

		return false;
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

	public XYZ ReadXYZ()
	{
		double x = this.ReadDouble();
		double y = this.ReadDouble();
		double z = this.ReadDouble();
		return new XYZ(x, y, z);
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