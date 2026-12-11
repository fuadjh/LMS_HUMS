const players = new WeakMap();
const escapeCue = s => s.replaceAll('&', '&amp;').replaceAll('<', '&lt;').replaceAll('>', '&gt;');

export function attach(video, transcript, fa, en, start, end) {
    if (players.has(video)) return;
    const controller = new AbortController();
    const state = { controller, transcript, tracks: {}, cues: {fa, en}, language: '', index: -1,
        start, end, startApplied: false, clip: Number.isInteger(start) && Number.isInteger(end) && end > start };
    players.set(video, state);
    if (typeof VTTCue === 'function') for (const [lang, cues] of Object.entries(state.cues)) {
        if (!cues.length) continue;
        const track = video.addTextTrack('subtitles', lang === 'fa' ? 'فارسی' : 'English', lang);
        for (const cue of cues) track.addCue(new VTTCue(cue.start, cue.end, escapeCue(cue.text)));
        track.mode = 'disabled';
        state.tracks[lang] = track;
    }
    const initial = () => {
        if (!state.clip || state.startApplied || !Number.isFinite(video.duration)) return;
        state.startApplied = true;
        if (state.start >= video.duration || state.end > Math.ceil(video.duration)) {
            state.clip = false;
            video.controls = false;
            video.pause();
            video.removeAttribute('src');
            video.load();
            transcript.closest('.study-video-shell')?.querySelector('[data-invalid-range]')?.removeAttribute('hidden');
            return;
        }
        video.currentTime = state.start;
    };
    const signal = controller.signal;
    video.addEventListener('loadedmetadata', initial, {signal});
    video.addEventListener('timeupdate', () => refresh(video), {signal});
    video.addEventListener('seeking', () => {
        if (!state.clip || !state.startApplied) return;
        if (video.currentTime < state.start) video.currentTime = state.start;
        else if (video.currentTime > state.end) video.currentTime = state.end;
    }, {signal});
    video.addEventListener('play', () => {
        if (state.clip && (video.currentTime < state.start || video.currentTime >= state.end)) video.currentTime = state.start;
    }, {signal});
    initial();
}
function refresh(video) {
    const s = players.get(video);
    if (!s) return;
    if (s.clip && video.currentTime >= s.end && !video.paused) { video.pause(); video.currentTime = Math.min(s.end, video.duration); }
    const current = (s.cues[s.language] || []).findIndex(c => c.start <= video.currentTime && c.end > video.currentTime);
    if (current === s.index) return;
    s.transcript.querySelector('[aria-current="true"]')?.removeAttribute('aria-current');
    if (current >= 0) s.transcript.querySelector(`[data-cue="${current}"]`)?.setAttribute('aria-current', 'true');
    s.index = current;
}
export function language(video, lang, overlay) {
    const state = players.get(video);
    if (!state) return;
    for (const [key, track] of Object.entries(state.tracks)) track.mode = key === lang && overlay ? 'showing' : 'disabled';
    state.language = lang;
    state.index = -2;
    refresh(video);
}
export function clock(video) {
    return [Math.floor(video.currentTime || 0), Number.isFinite(video.duration) ? Math.ceil(video.duration) : 0];
}
export function seek(video, value) {
    if (!Number.isFinite(video.duration) || value < 0 || value > video.duration) return;
    const s = players.get(video);
    if (s?.clip && (value < s.start || value >= s.end)) return;
    video.currentTime = value;
}
export function releaseRange(video) { const s = players.get(video); if (s) s.clip = false; }
export function dispose(video) { players.get(video)?.controller.abort(); players.delete(video); video?.pause(); }
