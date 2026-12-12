using CSUtilities.Converters;
using CSUtilities.Text;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace ACadSharp;

internal static partial class CadUtils
{
	private static readonly LineWeightType[] _indexedValue = new LineWeightType[]
	{
			 LineWeightType.W0,
			 LineWeightType.W5,
			 LineWeightType.W9,
			 LineWeightType.W13,
			 LineWeightType.W15,
			 LineWeightType.W18,
			 LineWeightType.W20,
			 LineWeightType.W25,
			 LineWeightType.W30,
			 LineWeightType.W35,
			 LineWeightType.W40,
			 LineWeightType.W50,
			 LineWeightType.W53,
			 LineWeightType.W60,
			 LineWeightType.W70,
			 LineWeightType.W80,
			 LineWeightType.W90,
			 LineWeightType.W100,
			 LineWeightType.W106,
			 LineWeightType.W120,
			 LineWeightType.W140,
			 LineWeightType.W158,
			 LineWeightType.W200,
			 LineWeightType.W211
	};

	private static readonly CodePage[] _pageCodes = new CodePage[]
	{
		CodePage.Unknown,
		CodePage.Usascii,
		CodePage.Iso88591,
		CodePage.Iso88592,
		CodePage.Iso88593,
		CodePage.Iso88594,
		CodePage.Iso88595,
		CodePage.Iso88596,
		CodePage.Iso88597,
		CodePage.Iso88598,
		CodePage.Iso88599,
		CodePage.Ibm437,
		CodePage.Ibm850,
		CodePage.Ibm852,
		CodePage.Ibm855,
		CodePage.Ibm857,
		CodePage.Ibm860,
		CodePage.Ibm861,
		CodePage.Ibm863,
		CodePage.Ibm864,
		CodePage.Ibm865,
		CodePage.Ibm869,
		CodePage.Shift_jis,
		CodePage.Macintosh,
		CodePage.big5,
		CodePage.Ksc5601,
		CodePage.Johab,
		CodePage.Cp866,
		CodePage.Windows1250,
		CodePage.Windows1251,
		CodePage.Windows1252,
		CodePage.Gb2312,
		CodePage.Windows1253,
		CodePage.Windows1254,
		CodePage.Windows1255,
		CodePage.Windows1256,
		CodePage.Windows1257,
		CodePage.Windows874,
		CodePage.Shift_jis,
		CodePage.Gb2312,
		CodePage.Ksc5601,
		CodePage.big5,
		CodePage.Johab,
		CodePage.Utf16,
		CodePage.Windows1258
	};

	private static Dictionary<string, CodePage> _dxfEncodingMap = new Dictionary<string, CodePage>
	{
		{"gb2312"    ,CodePage.Gb2312},
		{"kcs5601"   ,CodePage.Ksc5601},
		{"ascii"     ,CodePage.Usascii},
		{"big5"      ,CodePage.big5},
		{"johab"     ,CodePage.Johab},
		{"mac-roman" ,CodePage.Xmacromanian},
		{"dos437"    ,CodePage.Ibm437},
		{"dos850"    ,CodePage.Ibm850},
		{"dos852"    ,CodePage.Ibm852},
		{"dos737"    ,CodePage.Ibm737},
		{"dos866"    ,CodePage.Cp866},
		{"dos855"    ,CodePage.Ibm855},
		{"dos857"    ,CodePage.Ibm857},
		{"dos860"    ,CodePage.Ibm860},
		{"dos861"    ,CodePage.Ibm861},
		{"dos863"    ,CodePage.Ibm863},
		{"dos864"    ,CodePage.Ibm864},
		{"dos865"    ,CodePage.Ibm865},
		{"dos869"    ,CodePage.Ibm869},
		{"dos720"    ,CodePage.Dos720},
		{"dos775"    ,CodePage.Ibm775},
		{"dos932"    ,CodePage.Shift_jis},
		{"dos950"    ,CodePage.big5},
		{"ansi_874"  ,CodePage.Windows874},
		{"ansi_932"  ,CodePage.Shift_jis},
		{"ansi_936"  ,CodePage.Gb2312},
		{"ansi_950"  ,CodePage.big5},
		{"ansi_1250" ,CodePage.Windows1250},
		{"ansi1250"  ,CodePage.Windows1250},
		{"ansi_1251" ,CodePage.Windows1251},
		{"ansi1251"  ,CodePage.Windows1251},
		{"ansi_1252" ,CodePage.Windows1252},
		{"ansi1252"  ,CodePage.Windows1252},
		{"ansi_1253" ,CodePage.Windows1253},
		{"ansi1253"  ,CodePage.Windows1253},
		{"ansi_1254" ,CodePage.Windows1254},
		{"ansi1254"  ,CodePage.Windows1254},
		{"ansi_1255" ,CodePage.Windows1255},
		{"ansi1255"  ,CodePage.Windows1255},
		{"ansi_1256" ,CodePage.Windows1256},
		{"ansi1256"  ,CodePage.Windows1256},
		{"ansi_1257" ,CodePage.Windows1257},
		{"ansi1257"  ,CodePage.Windows1257},
		{"iso8859-1" ,CodePage.Iso88591},
		{"iso88591"  ,CodePage.Iso88591},
		{"iso8859-2" ,CodePage.Iso88592},
		{"iso88592"  ,CodePage.Iso88592},
		{"iso8859-3" ,CodePage.Iso88593},
		{"iso88593"  ,CodePage.Iso88593},
		{"iso8859-4" ,CodePage.Iso88594},
		{"iso88594"  ,CodePage.Iso88594},
		{"iso8859-5" ,CodePage.Iso88595},
		{"iso88595"  ,CodePage.Iso88595},
		{"iso8859-6" ,CodePage.Iso88596},
		{"iso88596"  ,CodePage.Iso88596},
		{"iso8859-7" ,CodePage.Iso88597},
		{"iso88597"  ,CodePage.Iso88597},
		{"iso8859-8" ,CodePage.Iso88598},
		{"iso88598"  ,CodePage.Iso88598},
		{"iso8859-9" ,CodePage.Iso88599},
		{"iso88599"  ,CodePage.Iso88599},
		{"iso8859-10",CodePage.Iso885910},
		{"iso885910" ,CodePage.Iso885910},
		{"iso8859-13",CodePage.Iso885913},
		{"iso885913" ,CodePage.Iso885913},
		{"iso885915" ,CodePage.Iso885915},
		{"iso8859-15",CodePage.Iso885915},
	};

	public static void DateToJulian(DateTime date, out int jdate, out int miliseconds)
	{
		if (date < new DateTime(1, 1, 1, 12, 0, 0))
		{
			jdate = 0;
			miliseconds = 0;
			return;
		}

		date = date.AddHours(-12.0);
		int day = (int)Math.Floor((14.0 - date.Month) / 12.0);
		int year = date.Year + 4800 - day;
		int month = date.Month;
		jdate = date.Day + (int)System.Math.Floor((153.0 * (double)(month + 12 * day - 3) + 2.0) / 5.0) + 365 * year + (int)System.Math.Floor((double)year / 4.0) - (int)System.Math.Floor((double)year / 100.0) + (int)System.Math.Floor((double)year / 400.0) - 32045;
		miliseconds = date.Millisecond + date.Second * 1000 + date.Minute * 60000 + date.Hour * 3600000;
	}

	public static TimeSpan EditingTime(double elapsed)
	{
		int days = (int)elapsed;
		double fraction = elapsed - days;

		int hours = (int)(fraction * 24);
		fraction -= hours / 24.0;

		int minutes = (int)(fraction * 1440);
		fraction -= minutes / 1440.0;

		double decimalSeconds = fraction * 86400;
		int seconds = (int)decimalSeconds;
		int milliseconds = (int)((decimalSeconds - seconds) * 1000);

		return new TimeSpan(days, hours, minutes, seconds, milliseconds);
	}

	public static DateTime FromJulianCalendar(double date)
	{
		if (date < 1721426 || date > 5373484)
		{
			throw new ArgumentOutOfRangeException(nameof(date), "The valid values range from 1721426 and 5373484 that correspond to January 1, 1 and December 31, 9999 respectively.");
		}

		double julian = (int)date;
		double fraction = date - julian;

		int temp = (int)((julian - 1867216.25) / 36524.25);
		julian = julian + 1 + temp - (int)(temp / 4.0);

		int a = (int)julian + 1524;
		int b = (int)((a - 122.1) / 365.25);
		int c = (int)(365.25 * b);
		int d = (int)((a - c) / 30.6001);

		int months = d < 14 ? d - 1 : d - 13;
		int years = months > 2 ? b - 4716 : b - 4715;
		int days = a - c - (int)(30.6001 * d);

		int hours = (int)(fraction * 24);
		fraction -= hours / 24.0;
		int minutes = (int)(fraction * 1440);
		fraction -= minutes / 1440.0;

		double decimalSeconds = fraction * 86400;
		int seconds = (int)decimalSeconds;
		int milliseconds = (int)((decimalSeconds - seconds) * 1000);

		return new DateTime(years, months, days, hours, minutes, seconds, milliseconds);
	}

	/// <summary>
	/// Converts the 16 bytes of a SYSTEMTIME structure into a date. The day of the week is ignored.
	/// </summary>
	/// <param name="array">The 16 bytes that represent the date.</param>
	/// <returns>The date represented by the bytes.</returns>
	public static DateTime FromSystemTime(byte[] array)
	{
		int year = LittleEndianConverter.Instance.ToInt16(array.Take(2).ToArray());
		int month = LittleEndianConverter.Instance.ToInt16(array.Skip(2).Take(2).ToArray());
		int day = LittleEndianConverter.Instance.ToInt16(array.Skip(6).Take(2).ToArray());
		int hour = LittleEndianConverter.Instance.ToInt16(array.Skip(8).Take(2).ToArray());
		int minute = LittleEndianConverter.Instance.ToInt16(array.Skip(10).Take(2).ToArray());
		int second = LittleEndianConverter.Instance.ToInt16(array.Skip(12).Take(2).ToArray());
		int millisecond = LittleEndianConverter.Instance.ToInt16(array.Skip(14).Take(2).ToArray());

		return new DateTime(year, month, day, hour, minute, second, millisecond);
	}

	public static int GetCodeIndex(CodePage code)
	{
		return _pageCodes.ToList().IndexOf(code);
	}

	public static CodePage GetCodePage(string value)
	{
		if (_dxfEncodingMap.TryGetValue(value.ToLowerInvariant(), out CodePage code))
		{
			return code;
		}
		else
		{
			return CodePage.Unknown;
		}
	}

	public static CodePage GetCodePage(int value)
	{
		return _pageCodes.ElementAtOrDefault(value);
	}

	public static string GetCodePageName(CodePage value)
	{
		return _dxfEncodingMap.FirstOrDefault(o => o.Value == value).Key;
	}

	public static Encoding GetIndexedEncoding(int index)
	{
		CodePage code = CadUtils.GetCodePage(index);
		return CadUtils.GetListedEncoding(code);
	}

	public static Encoding GetListedEncoding(string codePage)
	{
		CodePage code = CadUtils.GetCodePage(codePage);
		return CadUtils.GetListedEncoding(code);
	}

	public static Encoding GetListedEncoding(CodePage code)
	{
		try
		{
#if !NET48
			Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
#endif
			return Encoding.GetEncoding((int)code);
		}
		catch (Exception ex)
		{
		}

		return TextEncoding.Windows1252();
	}

	public static string GetNameFromVersion(ACadVersion version)
	{
		return version.ToString().Replace('_', '.');
	}

	public static ACadVersion GetVersionFromName(string name)
	{
		//Modify the format of the name
		string vname = name.Replace('.', '_').ToUpperInvariant();

		if (Enum.TryParse(vname, out ACadVersion version))
			return version;
		else
			return ACadVersion.Unknown;
	}

	public static byte ToIndex(LineWeightType value)
	{
		byte result = 0;
		switch (value)
		{
			case LineWeightType.Default:
				result = 31;
				break;
			case LineWeightType.ByBlock:
				result = 30;
				break;
			case LineWeightType.ByLayer:
				result = 29;
				break;
			default:
				result = (byte)Array.IndexOf(_indexedValue, value);
				if (result < 0)
				{
					result = 31;
				}
				break;
		}

		return result;
	}

	public static double ToJulianCalendar(DateTime date)
	{
		int year = date.Year;
		int month = date.Month;
		int day = date.Day;
		double hour = date.Hour;
		double minute = date.Minute;
		double second = date.Second;
		double millisecond = date.Millisecond;
		double fraction = day + hour / 24.0 + minute / 1440.0 + (second + millisecond / 1000) / 86400.0;

		if (month < 3)
		{
			year -= 1;
			month += 12;
		}

		int a = year / 100;
		int b = 2 - a + a / 4;
		int c;
		if (year < 0)
		{
			c = (int)(365.25 * year - 0.75);
		}
		else
		{
			c = (int)(365.25 * year);
		}

		int d = (int)(30.6001 * (month + 1));
		return b + c + d + 1720995 + fraction;
	}

	/// <summary>
	/// Converts a date into the 16 bytes of a SYSTEMTIME structure: year, month, day of the week, day, hour, minute, second and millisecond, each one as a little endian short.
	/// </summary>
	/// <param name="date">The date to convert.</param>
	/// <returns>The 16 bytes that represent the date.</returns>
	public static byte[] ToSystemTime(DateTime date)
	{
		byte[] array = new byte[16];
		var stream = new MemoryStream(array);

		stream.Write(LittleEndianConverter.Instance.GetBytes((short)date.Year), 0, 2);
		stream.Write(LittleEndianConverter.Instance.GetBytes((short)date.Month), 0, 2);
		stream.Write(LittleEndianConverter.Instance.GetBytes((short)date.DayOfWeek), 0, 2);
		stream.Write(LittleEndianConverter.Instance.GetBytes((short)date.Day), 0, 2);
		stream.Write(LittleEndianConverter.Instance.GetBytes((short)date.Hour), 0, 2);
		stream.Write(LittleEndianConverter.Instance.GetBytes((short)date.Minute), 0, 2);
		stream.Write(LittleEndianConverter.Instance.GetBytes((short)date.Second), 0, 2);
		stream.Write(LittleEndianConverter.Instance.GetBytes((short)date.Millisecond), 0, 2);

		return array;
	}

	public static LineWeightType ToValue(byte b)
	{
		switch (b)
		{
			case 28:
			case 29:
				return LineWeightType.ByLayer;
			case 30:
				return LineWeightType.ByBlock;
			case 31:
				return LineWeightType.Default;
			default:
				if (b < 0 || b >= _indexedValue.Length)
				{
					return LineWeightType.Default;
				}
				return _indexedValue[b];
		}
	}
}