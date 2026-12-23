// Browser capabilities only. The client and the API share the C# scheduling engine.
window.commonHours = {
  language: () => navigator.language,
  zone: () => Intl.DateTimeFormat().resolvedOptions().timeZone,
  setLanguage: (code) => {
    document.documentElement.lang = code;
  },
  revealStart: () => {
    const strip = document.getElementById('start-options');
    const chosen = strip?.querySelector('[aria-pressed="true"]');
    if (!chosen) return;
    const left = chosen.offsetLeft;
    const right = left + chosen.offsetWidth;
    if (left < strip.scrollLeft || right > strip.scrollLeft + strip.clientWidth) {
      strip.scrollLeft = left - (strip.clientWidth - chosen.offsetWidth) / 2;
    }
  },
  copy: (text) => navigator.clipboard.writeText(text),
  download: (text) => {
    const link = document.createElement('a');
    link.download = 'common-hours.ics';
    link.href = URL.createObjectURL(new Blob([text], { type: 'text/calendar;charset=utf-8' }));
    document.body.append(link);
    link.click();
    link.remove();
    setTimeout(() => URL.revokeObjectURL(link.href), 2000);
  },
  show: (id) => document.getElementById(id).showModal(),
  close: (id) => document.getElementById(id).close(),
};
