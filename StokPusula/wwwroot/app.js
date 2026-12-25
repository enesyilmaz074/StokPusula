window.stokPusula = {
    ac: d => { if (d && !d.open) d.showModal(); },
    kopyala: async metin => {
        try { await navigator.clipboard.writeText(metin); return true; }
        catch {
            // Güvenli bağlantı yoksa (http) eski yöntem
            const t = document.createElement('textarea');
            t.value = metin; t.style.position = 'fixed'; t.style.opacity = '0';
            document.body.appendChild(t); t.select();
            const oldu = document.execCommand('copy'); t.remove(); return oldu;
        }
    }
};
// Telefonda menüden bir sayfa seçilince menü kapanır.
document.addEventListener('click', e => { if (e.target.closest('.yan nav a')) document.querySelector('.yan')?.classList.remove('acik'); });
