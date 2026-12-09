// Keep raw PCM local until the user chooses to attach it. The output is silent.
class RaVoiceCapture extends AudioWorkletProcessor {
    constructor() {
        super();
        this.buf = new Float32Array(2048);
        this.count = 0;
        this.finished = false;
        this.port.onmessage = () => {
            if (this.finished) return;
            this.finished = true;
            this.flush();
            this.port.postMessage(null);
        };
    }
    flush() {
        if (!this.count) return;
        const samples = this.buf.slice(0, this.count);
        this.port.postMessage(samples, [samples.buffer]);
        this.count = 0;
    }
    process(inputs) {
        if (this.finished) return false;
        const input = inputs[0]?.[0];
        if (input) for (const sample of input) {
            this.buf[this.count++] = sample;
            if (this.count === this.buf.length) this.flush();
        }
        return true;
    }
}
registerProcessor('ra-voice-capture', RaVoiceCapture);
