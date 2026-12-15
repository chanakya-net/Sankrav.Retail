import { nullableTrimmed, optionalTrimmed } from './string.util';

describe('string.util', () => {
  it('nullableTrimmed returns trimmed text or null for blank/missing values', () => {
    expect(nullableTrimmed('  hello  ')).toBe('hello');
    expect(nullableTrimmed('   ')).toBeNull();
    expect(nullableTrimmed('')).toBeNull();
    expect(nullableTrimmed(null)).toBeNull();
    expect(nullableTrimmed(undefined)).toBeNull();
  });

  it('optionalTrimmed returns trimmed text or undefined for blank/missing values', () => {
    expect(optionalTrimmed('  world  ')).toBe('world');
    expect(optionalTrimmed('   ')).toBeUndefined();
    expect(optionalTrimmed('')).toBeUndefined();
    expect(optionalTrimmed(null)).toBeUndefined();
    expect(optionalTrimmed(undefined)).toBeUndefined();
  });
});
