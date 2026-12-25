import { useCallback, useEffect, useRef } from "react";

/** Local addresses for photos the person picked. */
export function usePhotoPreviews() {
  // A thumbnail's address is a handle on memory. It is released when the photo is removed, when the server's
  // stored address replaces it in the transcript, or when the screen goes - never while something still shows it.
  const previews = useRef(new Set<string>());
  const preview = useCallback((file: File) => {
    const url = URL.createObjectURL(file);
    previews.current.add(url);
    return url;
  }, []);
  const release = useCallback((url: string) => {
    if (!previews.current.delete(url)) return;
    URL.revokeObjectURL(url);
  }, []);
  useEffect(
    () => () => {
      for (const url of previews.current) URL.revokeObjectURL(url);
      previews.current.clear();
    },
    [],
  );

  return { preview, release };
}
