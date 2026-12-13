const DECIMAL_TEXT = /^(-?)(\d+)(?:\.(\d+))?(?:e([+-]?\d+))?$/i;

export function roundDiv(numerator: bigint, denominator: bigint): bigint {
  if (denominator <= 0n) throw new RangeError('Denominator must be positive.');
  const magnitude = numerator < 0n ? -numerator : numerator;
  let quotient = magnitude / denominator;
  if ((magnitude % denominator) * 2n >= denominator) quotient += 1n;
  return numerator < 0n ? -quotient : quotient;
}

// Parses the number's shortest decimal text (what JSON carries), so 0.1 is exactly one tenth, then rounds to the scale.
export function toScaled(value: number, scale: number): bigint {
  if (!Number.isFinite(value)) throw new RangeError(`Amount ${value} is not a finite number.`);
  const match = DECIMAL_TEXT.exec(String(value));
  if (!match) throw new RangeError(`Amount ${value} has an unsupported format.`);

  const [, sign, integerDigits, fractionDigits = '', exponent = '0'] = match;
  const digits = BigInt(integerDigits + fractionDigits);
  const shift = Number(exponent) - fractionDigits.length + scale;
  const magnitude = shift >= 0 ? digits * 10n ** BigInt(shift) : roundDiv(digits, 10n ** BigInt(-shift));
  return sign === '-' ? -magnitude : magnitude;
}

export function fromScaled(value: bigint, scale: number): number {
  return Number(value) / 10 ** scale;
}
