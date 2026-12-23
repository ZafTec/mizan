import Image from "next/image";

/** A coach's photo, or their initial on the hairline fill: 44px, round. */
export function CoachAvatar({
  image,
  name,
}: {
  image?: string | null;
  name: string;
}) {
  if (image)
    return (
      <span className="relative size-11 shrink-0 overflow-hidden rounded-full">
        <Image src={image} alt="" fill sizes="44px" className="object-cover" />
      </span>
    );
  return (
    <span
      aria-hidden="true"
      className="flex size-11 shrink-0 items-center justify-center rounded-full bg-hair font-semibold"
    >
      {name.charAt(0).toUpperCase() || "?"}
    </span>
  );
}
