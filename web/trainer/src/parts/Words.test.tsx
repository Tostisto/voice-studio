// @vitest-environment jsdom
import { act, fireEvent, render } from '@testing-library/react';
import { expect, it } from 'vitest';
import { Words } from './Words';

const nothing = () => undefined;

it('keeps what was typed while the text was being saved', async () => {
  let saved: () => void = nothing;
  const { getByRole } = render(<Words label="Text" lang="cs" value="Jedna." save={() => new Promise<void>((resolve) => (saved = resolve))} />);
  const field = getByRole('textbox') as HTMLTextAreaElement;
  fireEvent.change(field, { target: { value: 'Dva.' } });
  fireEvent.blur(field);
  fireEvent.change(field, { target: { value: 'Dva a tři.' } });
  await act(async () => saved());
  expect(field.value).toBe('Dva a tři.');
});
