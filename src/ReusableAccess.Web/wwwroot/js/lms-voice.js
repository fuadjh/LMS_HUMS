const items = new WeakMap();
const stopTracks = stream => stream?.getTracks().forEach(track => track.stop());

export function makeWave(buffers, inputRate, outputRate, maxFrames) {
    const source = new Float32Array(buffers.reduce((n, block) => n + block.length, 0));
    let offset = 0;
    for (const block of buffers) { source.set(block, offset); offset += block.length; }
    const step = inputRate / outputRate;
    const frames = Math.min(maxFrames, Math.floor(source.length / step));
    if (frames < outputRate * 0.2) return null;
    const pcm = new DataView(new ArrayBuffer(44 + 2 * frames));
    const label = (at, value) => [...value].forEach((ch, i) => pcm.setUint8(at + i, ch.charCodeAt(0)));
    label(0, 'RIFF'); pcm.setUint32(4, pcm.byteLength - 8, true); label(8, 'WAVEfmt ');
    pcm.setUint32(16, 16, true); pcm.setUint16(20, 1, true); pcm.setUint16(22, 1, true);
    pcm.setUint32(24, outputRate, true); pcm.setUint32(28, 2 * outputRate, true);
    pcm.setUint16(32, 2, true); pcm.setUint16(34, 16, true);
    label(36, 'data'); pcm.setUint32(40, 2 * frames, true);
    for (let i = 0; i < frames; i++) {
        const lo = Math.floor(i * step), hi = Math.min(source.length, Math.max(lo + 1, Math.floor((i + 1) * step)));
        let total = 0;
        for (let j = lo; j < hi; j++) total += source[j];
        const avg = Math.max(-1, Math.min(1, total / (hi - lo)));
        pcm.setInt16(44 + 2 * i, Math.round(avg * (avg < 0 ? 32768 : 32767)), true);
    }
    return new Blob([pcm.buffer], { type: 'audio/wav' });
}

export function init(root, dotnet, sampleRate, seconds) {
    if (items.has(root)) return;
    const el = name => root.querySelector(`[data-voice-${name}]`);
    const hold = el('hold'), add = el('add'), remove = el('remove'), player = el('player'), status = el('status');
    const abort = new AbortController(), opts = { signal: abort.signal };
    const note = text => { status.textContent = text; };
    const Context = window.AudioContext || window.webkitAudioContext;
    const supported = Boolean(window.isSecureContext && navigator.mediaDevices?.getUserMedia && Context && window.AudioWorkletNode);
    let disabled = true, linked = false, staged = false, uploading = false, permissionPending = false;
    let active, finishing, blob, url, transfer, draftId;
    const refresh = () => {
        hold.disabled = !supported || disabled || linked || staged || Boolean(blob || finishing) || (permissionPending && !active);
        add.disabled = remove.disabled = disabled || uploading;
        add.hidden = remove.hidden = !blob || staged || linked;
        player.hidden = !url;
        hold.classList.toggle('ra-voice-active', Boolean(active?.node));
        hold.textContent = active?.node ? 'در حال ضبط… رها کنید تا متوقف شود' : 'برای ضبط نگه دارید';
    };
    function drop() {
        blob = null; draftId = null;
        if (url) { player.pause(); player.removeAttribute('src'); player.load(); URL.revokeObjectURL(url); url = null; }
    }
    function release(session) {
        clearTimeout(session.timer);
        stopTracks(session.stream);
        session.source?.disconnect();
    }
    function closeAudio(session) {
        session.node?.port.close(); session.node?.disconnect();
        if (session.context?.state !== 'closed') session.context?.close().catch(() => {});
    }
    function complete(session, timeout = false) {
        clearTimeout(session.flushTimer);
        closeAudio(session);
        if (finishing !== session) return;
        finishing = null;
        if (!abort.signal.aborted && !disabled) {
            blob = timeout ? null : makeWave(session.buffers, session.context.sampleRate, sampleRate, Math.floor(sampleRate * seconds));
            if (blob) { draftId = crypto.randomUUID(); url = URL.createObjectURL(blob); player.src = url; note('ویس آمادهٔ پیش‌شنوی است؛ هنوز ارسال نشده.'); }
            else note('ضبط کامل نشد یا خیلی کوتاه بود؛ دوباره نگه دارید.');
        }
        refresh();
    }
    function stop(id, keep) {
        if (!active || active.id !== id) return;
        const session = active;
        active = null;
        release(session); // Stop the microphone now, even while the worklet flushes.
        if (session.node && keep) {
            finishing = session;
            session.node.port.postMessage('finish');
            session.flushTimer = setTimeout(() => complete(session, true), 1000);
        } else {
            closeAudio(session);
            note(keep ? 'پس از اعطای دسترسی، دکمه را دوباره نگه دارید.' : 'ضبط لغو شد.');
        }
        refresh();
    }
    function cancel() { if (active) stop(active.id, false); }
    async function start(id) {
        if (!supported || disabled || linked || staged || active || blob || finishing || permissionPending) return;
        const session = { id, buffers: [], frames: 0 };
        active = session;
        permissionPending = true;
        note('در حال آماده‌سازی میکروفون…'); refresh();
        const current = () => active === session && root.isConnected && !abort.signal.aborted && !disabled && !document.hidden;
        try {
            const context = session.context = new Context();
            if (!context.audioWorklet) throw new Error('AudioWorklet unavailable');
            // Resume in the user gesture. The permission request may outlive the hold.
            const ready = Promise.all([context.resume(), context.audioWorklet.addModule(new URL('./lms-voice-worklet.js', import.meta.url))]);
            ready.catch(() => {});
            const stream = await navigator.mediaDevices.getUserMedia({ audio: { channelCount: 1 }, video: false });
            if (!current()) { stopTracks(stream); return; }
            session.stream = stream;
            await ready;
            if (!current()) return;
            const source = session.source = context.createMediaStreamSource(stream);
            const node = session.node = new AudioWorkletNode(context, 'ra-voice-capture', { channelCount: 1 });
            node.port.onmessage = ({ data }) => {
                if (active !== session && finishing !== session) return;
                if (data === null) { if (finishing === session) complete(session); return; }
                if (session.frames < context.sampleRate * seconds) { session.buffers.push(data); session.frames += data.length; }
                if (active === session && session.frames >= context.sampleRate * seconds) stop(id, true);
            };
            node.onprocessorerror = () => { if (active === session) stop(id, false); };
            stream.getAudioTracks().forEach(track => track.addEventListener('ended', () => { if (active === session) stop(id, false); }, { once: true }));
            source.connect(node); node.connect(context.destination);
            session.timer = setTimeout(() => stop(id, true), Math.ceil(seconds * 1000));
            note('ضبط فعال است. با رهاکردن دکمه ضبط متوقف می‌شود.'); refresh();
        } catch (error) {
            if (active === session) {
                stop(id, false);
                note(error?.name === 'NotAllowedError' ? 'اجازهٔ میکروفون داده نشد؛ تنظیمات مرورگر را بررسی کنید.' : 'میکروفون یا ضبط صوت در دسترس نیست.');
            }
        } finally {
            if (!current() && active === session) stop(id, false);
            permissionPending = false;
            refresh();
        }
    }
    hold.addEventListener('pointerdown', e => {
        if (!e.isPrimary || e.button !== 0 || hold.disabled) return;
        e.preventDefault(); hold.focus({ preventScroll: true });
        try { hold.setPointerCapture(e.pointerId); } catch { return; }
        void start(e.pointerId);
    }, opts);
    window.addEventListener('pointerup', e => stop(e.pointerId, true), { ...opts, capture: true });
    for (const event of ['pointercancel', 'lostpointercapture']) hold.addEventListener(event, e => stop(e.pointerId, false), opts);
    hold.addEventListener('contextmenu', e => e.preventDefault(), opts);
    hold.addEventListener('keydown', e => {
        if (e.code !== 'Space' && e.code !== 'Enter') return;
        e.preventDefault(); if (!e.repeat) void start(e.code);
    }, opts);
    window.addEventListener('keyup', e => stop(e.code, true), { ...opts, capture: true });
    hold.addEventListener('blur', cancel, opts);
    window.addEventListener('blur', cancel, opts);
    window.addEventListener('pagehide', () => dispose(root), opts);
    document.addEventListener('visibilitychange', () => { if (document.hidden) cancel(); }, opts);
    // Invalidate capture on DOM removal, including a circuit that replaces the modal.
    const observer = new MutationObserver(() => { if (!root.isConnected) dispose(root); });
    observer.observe(document.body, { childList: true, subtree: true });
    add.addEventListener('click', async () => {
        if (!blob || disabled || uploading || staged || linked) return;
        uploading = true; refresh(); note('در حال بارگذاری ویس…');
        try {
            if (await dotnet.invokeMethodAsync('StageVoice', blob.size, draftId)) staged = true;
            note(staged ? 'ویس پیوست شد؛ برای ثبت نهایی از دکمهٔ ارسال یا ثبت بازخورد استفاده کنید.' : 'بارگذاری تأیید نشد؛ ویس محلی برای تلاش دوباره باقی است.');
        } catch { note('ارتباط برقرار نیست؛ پس از اتصال دوباره تلاش کنید.'); }
        finally { uploading = false; refresh(); }
    }, opts);
    remove.addEventListener('click', () => { drop(); note('ویس محلی حذف شد.'); refresh(); hold.focus(); }, opts);
    items.set(root, {
        update(d, l, s) { disabled = d; linked = l; staged = s; if (disabled) cancel(); refresh(); },
        pending() { return Boolean(active || finishing || (blob && !staged && !linked)); },
        clear() { drop(); note('انتخاب ویس پاک شد.'); refresh(); },
        async send(id) {
            if (!blob || !uploading || !/^[\da-f]{8}(?:-[\da-f]{4}){3}-[\da-f]{12}$/i.test(id)) return;
            const request = transfer = new AbortController();
            const timer = setTimeout(() => request.abort(), 45000);
            try {
                const options = { mode: 'same-origin', redirect: 'error', cache: 'no-store', signal: request.signal };
                const token = await fetch('/bff/antiforgery-token', options);
                if (!token.ok) return;
                const { requestToken } = await token.json();
                if (!requestToken) return;
                await fetch('/bff/lms/uploads/' + id, { ...options, method: 'PUT', body: blob,
                    headers: { 'X-CSRF-TOKEN': requestToken, 'Content-Type': 'application/octet-stream' } });
            } catch { /* C# verifies the server-side ticket, including ambiguous network failures. */ }
            finally { clearTimeout(timer); if (transfer === request) transfer = null; }
        },
        dispose() {
            abort.abort(); observer.disconnect(); transfer?.abort(); cancel();
            if (finishing) { clearTimeout(finishing.flushTimer); closeAudio(finishing); finishing = null; }
            drop();
        }
    });
    if (!supported) note('ضبط به اتصال امن و مرورگر سازگار با میکروفون نیاز دارد.');
    refresh();
}
export const update = (root, disabled, linked, staged) => items.get(root)?.update(disabled, linked, staged);
export const pending = root => items.get(root)?.pending() ?? false;
export const clear = root => items.get(root)?.clear();
export const send = (root, id) => items.get(root)?.send(id);
export function dispose(root) { items.get(root)?.dispose(); items.delete(root); }
