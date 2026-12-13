// @vitest-environment jsdom
import { fireEvent, render } from '@testing-library/react';
import { expect, it, vi } from 'vitest';
import { useSpaceToRecord } from './keys';

const toggle = vi.fn<() => void>();

function Page() {
  useSpaceToRecord(toggle);
  return (
    <main>
      <button>Row</button>
      <textarea />
      <details open>
        <button>Test</button>
      </details>
      <dialog open>
        <button>Keep it</button>
      </dialog>
    </main>
  );
}

const press = (target: Element) => fireEvent.keyDown(target, { code: 'Space', key: ' ' });

it('records with space, except where space already means something', () => {
  const { getByText, getByRole } = render(<Page />);
  press(getByText('Row'));
  expect(toggle).toHaveBeenCalledTimes(1);
  press(getByRole('textbox'));
  press(getByText('Test'));
  press(getByText('Keep it'));
  fireEvent.keyDown(document.body, { key: 'Tab' });
  press(getByText('Row'));
  expect(toggle).toHaveBeenCalledTimes(1);
});
