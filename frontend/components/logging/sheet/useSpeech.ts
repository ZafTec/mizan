"use client";

import { useEffect, useRef, useState, useSyncExternalStore } from "react";

type Recognition = {
  lang: string;
  interimResults: boolean;
  continuous: boolean;
  onresult: ((event: RecognitionEvent) => void) | null;
  onerror: ((event: { error: string }) => void) | null;
  onend: (() => void) | null;
  start: () => void;
  stop: () => void;
  abort: () => void;
};
type RecognitionEvent = {
  resultIndex: number;
  results: ArrayLike<ArrayLike<{ transcript: string }> & { isFinal: boolean }>;
};
type RecognitionConstructor = new () => Recognition;

function recognitionConstructor(): RecognitionConstructor | null {
  if (typeof window === "undefined") return null;
  const scope = window as unknown as {
    SpeechRecognition?: RecognitionConstructor;
    webkitSpeechRecognition?: RecognitionConstructor;
  };
  return scope.SpeechRecognition ?? scope.webkitSpeechRecognition ?? null;
}

const noop = () => () => {};

/**
 * Speech to text in the browser, for the add box's mic. `supported` is false where the browser has no speech
 * recognition, and the mic is then not shown. The words land in the box; nothing is sent anywhere by this hook.
 */
export function useSpeech(onFinal: (text: string) => void) {
  const supported = useSyncExternalStore(
    noop,
    () => recognitionConstructor() !== null,
    () => false,
  );
  const [listening, setListening] = useState(false);
  const [heard, setHeard] = useState("");
  const [error, setError] = useState("");
  const recognition = useRef<Recognition | null>(null);
  const finalRef = useRef(onFinal);
  useEffect(() => {
    finalRef.current = onFinal;
  }, [onFinal]);

  useEffect(() => () => recognition.current?.abort(), []);

  function start() {
    const Constructor = recognitionConstructor();
    if (!Constructor) return;
    recognition.current?.abort();
    const instance = new Constructor();
    instance.lang = navigator.language || "en-US";
    instance.interimResults = true;
    instance.continuous = false;
    let finalText = "";
    instance.onresult = (event) => {
      let interim = "";
      for (let i = event.resultIndex; i < event.results.length; i++) {
        const result = event.results[i];
        if (result.isFinal) finalText += result[0].transcript;
        else interim += result[0].transcript;
      }
      setHeard((finalText + interim).trim());
    };
    instance.onerror = (event) => {
      setError(
        event.error === "not-allowed" || event.error === "service-not-allowed"
          ? "The browser did not allow the microphone."
          : event.error === "no-speech"
            ? "I did not hear anything. Try again, or type it."
            : "Voice input stopped. Type it instead.",
      );
    };
    instance.onend = () => {
      setListening(false);
      recognition.current = null;
      const text = finalText.trim();
      setHeard("");
      if (text) finalRef.current(text);
    };
    recognition.current = instance;
    setError("");
    setHeard("");
    setListening(true);
    try {
      instance.start();
    } catch {
      setListening(false);
      setError("Voice input could not start. Type it instead.");
    }
  }

  function stop() {
    recognition.current?.stop();
  }

  return { supported, listening, heard, error, start, stop };
}
