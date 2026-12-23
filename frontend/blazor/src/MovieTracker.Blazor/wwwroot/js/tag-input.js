// Blazor cannot cancel single keys, so this does it for the tag suggestions (Shared/TagInput.razor):
// the arrows must not move the caret, and Enter on a highlighted suggestion must not save the form.
document.addEventListener(
  'keydown',
  (event) => {
    const input = event.target;
    if (!input.matches?.('[data-tag-input][aria-expanded="true"]')) {
      return;
    }
    const picks = event.key === 'Enter' && input.hasAttribute('aria-activedescendant');
    if (picks || event.key === 'ArrowUp' || event.key === 'ArrowDown') {
      event.preventDefault();
    }
  },
  true,
);
