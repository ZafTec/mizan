/**
 * The sound of a timer that ended: three short notes, made here so there is no
 * file to load. A browser lets a page make sound only after a tap, so `prepare`
 * runs when a timer is started.
 */
let audio: AudioContext | null = null;

export function prepareAlarm() {
  try {
    audio ??= new AudioContext();
    if (audio.state === "suspended") void audio.resume();
  } catch {
    // No sound here. The timer still says on screen that it ended.
  }
}

export function ringAlarm() {
  try {
    navigator.vibrate?.([250, 120, 250]);
  } catch {
    // Vibration is off.
  }
  if (audio?.state !== "running") return;
  for (const [index, pitch] of [880, 880, 1175].entries()) {
    const at = audio.currentTime + index * 0.22;
    const tone = audio.createOscillator();
    const volume = audio.createGain();
    tone.frequency.value = pitch;
    volume.gain.setValueAtTime(0.0001, at);
    volume.gain.exponentialRampToValueAtTime(0.35, at + 0.02);
    volume.gain.exponentialRampToValueAtTime(0.0001, at + 0.18);
    tone.connect(volume).connect(audio.destination);
    tone.start(at);
    tone.stop(at + 0.2);
  }
}
