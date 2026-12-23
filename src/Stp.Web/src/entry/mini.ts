import { onBeforeUnmount, shallowRef, ref } from 'vue';

export function useMini() {
  const host = shallowRef<Window>();
  const compact = ref(false);
  let observer: MutationObserver | undefined;
  function close() {
    const w = host.value;
    host.value = undefined;
    compact.value = false;
    observer?.disconnect();
    if (w && !w.closed) w.close();
  }
  async function toggle() {
    if (compact.value) {
      close();
      window.focus();
      return;
    }
    const api = (
      window as Window & {
        documentPictureInPicture?: {
          requestWindow: (size: {
            width: number;
            height: number;
          }) => Promise<Window>;
        };
      }
    ).documentPictureInPicture;
    let w = await api
      ?.requestWindow({ width: 390, height: 550 })
      .catch(() => undefined);
    w ??= window.open('', '_blank', 'popup,width=390,height=550') ?? undefined;
    compact.value = true;
    if (!w) return;
    const d = w.document;
    d.title = 'STP · Biên mục';
    const sync = () => {
      d.documentElement.dataset.theme =
        document.documentElement.dataset.theme || 'light';
      d.documentElement.className = document.documentElement.className;
    };
    sync();
    observer = new MutationObserver(sync);
    observer.observe(document.documentElement, { attributes: true });
    for (const sheet of Array.from(document.styleSheets)) {
      try {
        const style = d.createElement('style');
        style.textContent = Array.from(
          sheet.cssRules,
          (rule) => rule.cssText,
        ).join('\n');
        d.head.append(style);
      } catch {
        if (sheet.href) {
          const link = d.createElement('link');
          link.rel = 'stylesheet';
          link.href = sheet.href;
          d.head.append(link);
        }
      }
    }
    w.addEventListener(
      'pagehide',
      () => {
        if (host.value === w) {
          host.value = undefined;
          compact.value = false;
          observer?.disconnect();
        }
      },
      { once: true },
    );
    host.value = w;
  }
  onBeforeUnmount(close);
  return { host, compact, toggle };
}
