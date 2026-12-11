namespace KeepOffline.Services;

internal static class KeepScript
{
    // Trích xuất ghi chú từ DOM keep.google.com (selector đã kiểm chứng với bản Keep hiện tại)
    public const string ExtractNotes = """
        (async () => {
          const sleep = ms => new Promise(r => setTimeout(r, ms));
          const seen = new Map();
          const hash = s => { let h = 5381; for (let i = 0; i < s.length; i++) h = ((h << 5) + h + s.charCodeAt(i)) | 0; return (h >>> 0).toString(36); };
          const txt = el => (el ? (el.innerText || el.textContent || '') : '').replace(/ /g, ' ').trim();

          const collect = () => {
            const cards = document.querySelectorAll('.IZ65Hb-n0tgWb.IZ65Hb-WsjYwc-nUpftc');
            for (const card of cards) {
              const inner = card.querySelector('.IZ65Hb-TBnied') || card;
              const title = txt(card.querySelector('[role="textbox"][aria-label="Title"]'));
              const box = card.querySelector('.IZ65Hb-vIzZGf-bVEB4e-qJTHM');
              const lines = box ? [...box.querySelectorAll('p, br')].filter(n => n.tagName === 'P' || n.parentElement.tagName !== 'P').map(n => n.tagName === 'BR' ? '' : (n.textContent || '').replace(/\u00a0/g, ' ').trimEnd()) : [];
              const content = lines.join('\n').replace(/\n{3,}/g, '\n\n').trim();

              const checklist = [];
              for (const cb of card.querySelectorAll('[role="checkbox"], [aria-checked]')) {
                const row = cb.closest('[class*="CmtXsb"], [class*="ma6Yeb"], li') || cb.parentElement;
                const t = txt(row.querySelector('[contenteditable], [role="textbox"]')) || txt(row);
                if (t) checklist.push({ Text: t, Checked: cb.getAttribute('aria-checked') === 'true' });
              }

              const labels = [...new Set([...card.querySelectorAll('.IZ65Hb-jfdpUb label')]
                .filter(l => l.offsetParent !== null).map(l => txt(l)).filter(Boolean))];

              const images = [...new Set([...card.querySelectorAll('img')]
                .filter(im => im.naturalWidth >= 80 && im.naturalHeight >= 60 && !im.closest('button, [role="button"], [role="menuitem"]'))
                .map(im => im.currentSrc || im.src).filter(u => /^https:/.test(u)))];

              if (!title && !content && checklist.length === 0 && images.length === 0) continue;
              const key = hash(title + '|' + content + '|' + checklist.map(c => c.Text).join('|'));
              seen.set(key, {
                Id: key, Title: title, Content: content, Checklist: checklist,
                Color: getComputedStyle(inner).backgroundColor,
                Labels: labels, ImageUrls: images,
                IsPinned: !!card.querySelector('[aria-label="Unpin"]')
              });
            }
          };

          // Keep có thể tải lười khi cuộn: cuộn dần cho tới khi không còn ghi chú mới
          const scroller = document.scrollingElement;
          const start = scroller.scrollTop;
          collect();
          let stable = 0;
          for (let i = 0; i < 60 && stable < 3; i++) {
            const before = seen.size;
            scroller.scrollTop += Math.max(400, window.innerHeight * 0.8);
            await sleep(350);
            collect();
            stable = seen.size === before ? stable + 1 : 0;
          }
          scroller.scrollTop = start;
          return JSON.stringify([...seen.values()]);
        })()
        """;
}
