using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ACadSharp.IO.DWG
{
	/// <summary>
	/// Decodes the small, independently verified TCH_TEXT payload subset used by
	/// AC1032 / TDbText: text, height and rotation. The rest of the private
	/// payload remains opaque and is deliberately not exposed as semantics.
	/// </summary>
	internal static class TchTextPayloadDecoder
	{
		private const int NumericValueSlot = 13;
		private const int HeightSlot = 14;
		private const int RotationSlot = 15;

		public static bool TryDecode(
			byte[] rawPayload,
			long dataBits,
			out string value,
			out double height,
			out double rotationRadians)
		{
			value = null;
			height = 0;
			rotationRadians = 0;
			if (!TryReadStringSlots(rawPayload, dataBits, out string[] slots) || slots.Length <= RotationSlot)
			{
				return false;
			}

			if (!TryGetDigits(slots[HeightSlot], out string heightDigits)
				|| !TryDecodeHeight(heightDigits, out height)
				|| !TryGetDigits(slots[RotationSlot], out string rotationDigits)
				|| !TryDecodeRotation(rotationDigits, out rotationRadians))
			{
				return false;
			}

			value = slots[NumericValueSlot];
			return true;
		}

		/// <summary>
		/// Reads the TCH text-stream framing and string slots without interpreting
		/// the private meaning or encoding of individual slots.
		/// </summary>
		internal static bool TryReadStringSlots(byte[] rawPayload, long dataBits, out string[] slots)
		{
			slots = null;
			if (rawPayload == null || rawPayload.Length == 0 || dataBits < 24 || dataBits > rawPayload.Length * 8L)
			{
				return false;
			}

			long flagPosition = dataBits - 1;
			if (ReadBits(rawPayload, ref flagPosition, 1) == 0)
			{
				return false;
			}

			long last = dataBits - 17;
			var sizeReader = new BitCursor(rawPayload, last);
			int size = sizeReader.ReadBits(8) | (sizeReader.ReadBits(8) << 8);
			if ((size & 0x8000) != 0 || size < 0 || size > last)
			{
				return false;
			}

			var reader = new BitCursor(rawPayload, last - size);
			var result = new List<string>();
			while (reader.Position < last)
			{
				int kind = reader.ReadBits(2);
				int length = kind == 0 || kind == 1 ? reader.ReadBits(8) : kind == 2 ? 0 : 256;
				if (length < 0 || reader.Position + length * 16L > last)
				{
					return false;
				}

				var chars = new char[length];
				for (int i = 0; i < length; i++)
				{
					int low = reader.ReadBits(8);
					int high = reader.ReadBits(8);
					chars[i] = (char)(low | (high << 8));
				}

				result.Add(new string(chars));
			}

			if (reader.Position != last)
			{
				return false;
			}

			slots = result.ToArray();
			return true;
		}

		private static bool TryDecodeHeight(string digits, out double height)
		{
			height = 0;
			int separator = digits.IndexOf('U');
			if (separator != 16 || digits.LastIndexOf('U') != separator || digits.Length <= separator + 1)
			{
				return false;
			}

			string encodedFraction = digits.Substring(0, separator);
			string encodedInteger = digits.Substring(separator + 1);
			if (!AreAsciiDigits(encodedFraction))
			{
				return false;
			}

			char[] reversed = encodedInteger.ToCharArray();
			Array.Reverse(reversed);
			if (reversed.Length < 3)
			{
				return false;
			}

			// The second and zero-based trailing positions carry unrelated key
			// material; the remaining digits are the decimal integer part.
			string whole = reversed[1].ToString() + new string(reversed, 3, reversed.Length - 3);
			if (whole.Length == 0 || !ulong.TryParse(whole, NumberStyles.None, CultureInfo.InvariantCulture, out _))
			{
				return false;
			}

			// Reverse the already validated ASCII fraction explicitly.
			char[] fraction = encodedFraction.ToCharArray();
			Array.Reverse(fraction);
			string text = whole + "." + new string(fraction);
			return double.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out height)
				&& !double.IsNaN(height) && !double.IsInfinity(height) && height >= 0;
		}

		private static bool TryDecodeRotation(string digits, out double rotationRadians)
		{
			rotationRadians = 0;
			int separator = digits.IndexOf('U');
			if (separator != 16 || digits.LastIndexOf('U') != separator || digits.Length <= separator + 3)
			{
				return false;
			}

			string encodedFraction = digits.Substring(0, separator);
			string encodedInteger = digits.Substring(separator + 1);
			if (!AreAsciiDigits(encodedFraction))
			{
				return false;
			}

			char[] fraction = encodedFraction.ToCharArray();
			Array.Reverse(fraction);
			if (!double.TryParse("0." + new string(fraction), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double fractional)
				|| double.IsNaN(fractional) || double.IsInfinity(fractional))
			{
				return false;
			}

			bool negative = encodedInteger.IndexOf('T') >= 0;
			string integerDigits;
			char[] reversed;
			if (negative)
			{
				if (encodedInteger.Length < 4
					|| encodedInteger[encodedInteger.Length - 2] != 'T'
					|| encodedInteger.LastIndexOf('T') != encodedInteger.Length - 2)
				{
					return false;
				}

				// m integer radian digits occupy positions [0, m), followed by
				// one unrelated digit, T, and a trailing key digit.
				reversed = encodedInteger.Substring(0, encodedInteger.Length - 3).ToCharArray();
			}
			else
			{
				if (!AreAsciiDigits(encodedInteger) || encodedInteger.Length < 3)
				{
					return false;
				}

				int m = encodedInteger.Length - 2;
				reversed = (encodedInteger.Substring(0, m - 1) + encodedInteger.Substring(m, 1)).ToCharArray();
			}

			Array.Reverse(reversed);
			integerDigits = new string(reversed);
			if (integerDigits.Length == 0
				|| !ulong.TryParse(integerDigits, NumberStyles.None, CultureInfo.InvariantCulture, out ulong whole))
			{
				return false;
			}

			// The encoder splits the absolute angle in radians into a decimal
			// whole part and a sixteen-digit fractional part. The sign is carried
			// by the reverse-ordered integer suffix (T form), not by the fraction.
			rotationRadians = whole + fractional;
			if (negative)
			{
				rotationRadians = -rotationRadians;
			}

			return !double.IsNaN(rotationRadians) && !double.IsInfinity(rotationRadians);
		}

	internal static bool TryGetDigits(string encoded, out string digits)
		{
			digits = null;
			if (encoded == null || encoded.Length == 0 || (encoded.Length & 1) != 0)
			{
				return false;
			}

			var builder = new StringBuilder(encoded.Length / 2);
			for (int i = 0; i < encoded.Length; i += 2)
			{
			// Native numeric slots use Unicode U+0324..U+033D, not plain ASCII.
			// Validate the full code unit so a different high byte cannot alias
			// a valid alphabet member.
			int a = encoded[i] - 0x0324;
			int b = encoded[i + 1] - 0x0324;
			if (a < 0 || a >= 26 || b < 0 || b >= 26)
			{
				return false;
			}

				int value = ((a * 26 + b) ^ 0x34);
				if (value >= 0 && value <= 9)
				{
					builder.Append((char)('0' + value));
				}
				else if (value == 29)
				{
					builder.Append('T');
				}
				else if (value == 30)
				{
					builder.Append('U');
				}
				else
				{
					return false;
				}
			}

			digits = builder.ToString();
			return digits.Length > 0;
		}

		private static bool AreAsciiDigits(string value)
		{
			if (string.IsNullOrEmpty(value))
			{
				return false;
			}

			foreach (char c in value)
			{
				if (c < '0' || c > '9')
				{
					return false;
				}
			}

			return true;
		}

		private static int ReadBits(byte[] data, ref long position, int count)
		{
			int value = 0;
			for (int i = 0; i < count; i++)
			{
				long bit = position++;
				value = (value << 1) | ((data[(int)(bit >> 3)] >> (7 - (int)(bit & 7))) & 1);
			}

			return value;
		}

		private struct BitCursor
		{
			private readonly byte[] _data;

			public BitCursor(byte[] data, long position)
			{
				_data = data;
				this.Position = position;
			}

			public long Position { get; private set; }

			public int ReadBits(int count)
			{
				long position = this.Position;
				int value = TchTextPayloadDecoder.ReadBits(_data, ref position, count);
				this.Position = position;
				return value;
			}
		}
	}
}
