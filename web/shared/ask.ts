const part = <Tag extends keyof HTMLElementTagNameMap>(tag: Tag, props: object): HTMLElementTagNameMap[Tag] =>
  Object.assign(document.createElement(tag), props);

export function ask({ question, what, action, name }: { question: string; what: string; action: string; name?: string }): Promise<boolean> {
  const dialog = document.createElement('dialog');
  const form = part('form', { method: 'dialog', className: 'stack' });
  const yes = part('button', { className: 'button primary', value: 'yes', textContent: action });
  const no = part('button', { className: 'button', value: '', textContent: 'Keep it', formNoValidate: true });
  const row = part('div', { className: 'row' });
  row.append(yes, no);
  const heading = part('h2', { textContent: question, id: 'question' });
  form.append(heading, part('p', { textContent: what }));
  if (name) {
    const label = part('label', { className: 'field', textContent: `Type ${name} to confirm` });
    const input = part('input', { required: true, autocomplete: 'off' });
    input.addEventListener('input', () => input.setCustomValidity(input.value.trim() === name ? '' : `Type ${name}`));
    label.append(input);
    form.append(label);
  }
  form.append(row);
  dialog.append(form);
  dialog.setAttribute('aria-labelledby', heading.id);
  dialog.setAttribute('closedby', 'any');
  document.body.append(dialog);
  dialog.showModal();
  if (!name) no.focus();
  return new Promise((answer) =>
    dialog.addEventListener('close', () => {
      dialog.remove();
      answer(dialog.returnValue === 'yes');
    }),
  );
}

export const askForVoice = (name: string, what: string) =>
  ask({ question: `Delete ${name}?`, what: `${what} This cannot be undone.`, action: 'Delete for good', name });
