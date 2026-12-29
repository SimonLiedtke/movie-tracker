import { describe, expect, it } from 'vitest';
import {
  formatDate,
  formatDateTime,
  formatDay,
  formatIsoWithWeekday,
  formatMonth,
  monthOf,
  todayIso,
  yearOf,
} from './dates';

describe('date formatting', () => {
  it('formats the month', () => {
    expect(formatMonth('2026-11-07')).toBe('November 2026');
  });

  it('formats a point in time with date and time in the local time zone', () => {
    // Noon UTC is on the same day in every time zone from UTC-12 to UTC+11.
    expect(formatDateTime('2026-11-07T12:00:00Z')).toMatch(
      /^Nov (6|7|8), 2026, \d{1,2}:\d{2}\s?[AP]M$/,
    );
  });

  it('formats the day with its weekday', () => {
    expect(formatDay('2026-11-07')).toBe('Sat 7');
  });

  it('formats an ISO date with its weekday', () => {
    expect(formatIsoWithWeekday('2026-11-07')).toBe('Sat 2026-11-07');
  });

  it('formats a full date', () => {
    expect(formatDate('2026-01-31')).toBe('January 31, 2026');
  });

  it('takes the year of a date', () => {
    expect(yearOf('1979-05-25')).toBe('1979');
    expect(yearOf(null)).toBe('');
    expect(yearOf(undefined)).toBe('');
  });

  it('takes the month of a date', () => {
    expect(monthOf('2026-11-07')).toBe('2026-11');
  });

  it("knows today's date in the local time zone", () => {
    expect(todayIso()).toMatch(/^\d{4}-\d{2}-\d{2}$/);
  });
});
