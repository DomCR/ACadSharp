using ACadSharp.Acis;
using System;
using System.Globalization;

namespace ACadSharp.IO.Acis;

internal interface IAcisStreamReader
{
	double ReadDouble();

	string ReadEntityType();

	void ReadHeader(AcisHeader header);

	int ReadInt32();

	string ReadString();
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

internal class SabStreamReader : IAcisStreamReader
{
	public double ReadDouble()
	{
		throw new NotImplementedException();
	}

	public string ReadEntityType()
	{
		throw new NotImplementedException();
	}

	public void ReadHeader(AcisHeader header)
	{
		throw new NotImplementedException();
	}

	public int ReadInt32()
	{
		throw new NotImplementedException();
	}

	public string ReadString()
	{
		throw new NotImplementedException();
	}
}