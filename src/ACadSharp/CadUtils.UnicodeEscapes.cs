using System;
using System.Text;
using System.Text.RegularExpressions;

namespace ACadSharp;

internal static partial class CadUtils
{
	private static readonly Regex _unicodeEscape = new Regex(@"\\[Uu]\+([0-9A-Fa-f]{4})", RegexOptions.CultureInvariant | RegexOptions.Compiled);

	/// <summary>
	/// Replaces AutoCAD's <c>\U+XXXX</c> escapes with the characters they stand for.
	/// </summary>
	/// <remarks>
	/// Files before AutoCAD 2007 store text in the drawing code page; a character outside that code page is written as
	/// <c>\U+XXXX</c>. AutoCAD and other readers show the character, so the in-memory document keeps the decoded text.
	/// </remarks>
	public static string DecodeUnicodeEscapes(string value)
	{
		if (string.IsNullOrEmpty(value) || value.IndexOf("\\U+", StringComparison.OrdinalIgnoreCase) < 0)
		{
			return value;
		}

		return _unicodeEscape.Replace(value, m => ((char)Convert.ToInt32(m.Groups[1].Value, 16)).ToString());
	}

	/// <summary>
	/// Encoder fallback that writes characters missing from the code page as AutoCAD <c>\U+XXXX</c> escapes,
	/// so text written to a file before AutoCAD 2007 keeps every character.
	/// </summary>
	internal sealed class UnicodeEscapeEncoderFallback : EncoderFallback
	{
		public override int MaxCharCount => 7;

		public override EncoderFallbackBuffer CreateFallbackBuffer() => new Buffer();

		private sealed class Buffer : EncoderFallbackBuffer
		{
			private string _value = string.Empty;
			private int _index;

			public override int Remaining => this._value.Length - this._index;

			public override bool Fallback(char charUnknown, int index)
			{
				this._value = $"\\U+{(int)charUnknown:X4}";
				this._index = 0;
				return true;
			}

			public override bool Fallback(char charUnknownHigh, char charUnknownLow, int index)
			{
				//Characters outside the basic plane have no \U+ form with four digits
				this._value = "?";
				this._index = 0;
				return true;
			}

			public override char GetNextChar() => this._index < this._value.Length ? this._value[this._index++] : '\0';

			public override bool MovePrevious()
			{
				if (this._index == 0)
				{
					return false;
				}

				this._index--;
				return true;
			}

			public override void Reset()
			{
				this._value = string.Empty;
				this._index = 0;
			}
		}
	}
}
