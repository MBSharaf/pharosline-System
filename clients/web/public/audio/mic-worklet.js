// Turns the microphone into 16 kHz, 16-bit chunks of 40 ms, which is what the live call expects.
class MicWorklet extends AudioWorkletProcessor {
  constructor() {
    super();
    this.step = sampleRate / 16000;
    this.sum = 0;
    this.count = 0;
    this.position = 0;
    this.chunk = new Int16Array(640);
    this.filled = 0;
  }

  process(inputs) {
    const samples = inputs[0]?.[0];
    if (!samples) return true;
    for (const sample of samples) {
      this.sum += sample;
      this.count += 1;
      this.position += 1;
      if (this.position < this.step) continue;
      this.position -= this.step;
      const value = Math.max(-1, Math.min(1, this.sum / this.count));
      this.sum = 0;
      this.count = 0;
      this.chunk[this.filled++] = value * 32767;
      if (this.filled === this.chunk.length) {
        this.port.postMessage(this.chunk.buffer, [this.chunk.buffer]);
        this.chunk = new Int16Array(640);
        this.filled = 0;
      }
    }
    return true;
  }
}
registerProcessor('mic-worklet', MicWorklet);
