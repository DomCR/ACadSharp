using System;

namespace ACadSharp.IO.DWG
{
	/// <summary>
	/// Decodes only the verified raw text slot of an AC1032 / TDbMText payload.
	/// Numeric slots and the remaining private fields are deliberately opaque.
	/// </summary>
	internal static class TchMTextPayloadDecoder
	{
		private const int ValueSlot = 13;
		private const int VerifiedSlotCount = 20;

		public static bool TryDecode(byte[] rawPayload, long dataBits, out string value)
		{
			value = null;
			if (!TchTextPayloadDecoder.TryReadStringSlots(rawPayload, dataBits, out string[] slots)
				|| slots.Length != VerifiedSlotCount)
			{
				return false;
			}

			string rawText = slots[ValueSlot];
			if (!IsWellFormedUtf16(rawText))
			{
				return false;
			}

			// Do not normalise line endings here: authored T30 records have
			// both embedded CRCRLF and trailing CRLF variants.
			value = rawText;
			return true;
		}

		internal static bool IsWellFormedUtf16(string value)
		{
			if (value == null)
			{
				return false;
			}

			for (int i = 0; i < value.Length; i++)
			{
				char current = value[i];
				if (char.IsHighSurrogate(current))
				{
					if (i + 1 >= value.Length || !char.IsLowSurrogate(value[i + 1]))
					{
						return false;
					}

					i++;
				}
				else if (char.IsLowSurrogate(current))
				{
					return false;
				}
			}

			return true;
		}
	}
}
