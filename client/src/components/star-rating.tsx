import { useState } from "react";
import { Star } from "lucide-react";
import { cn } from "@/lib/utils";

/**
 * Ten-star rating on a 1-10 scale (one star per point), matching what MAL/AniList
 * expect. Clicking the star that equals the current value clears the rating (sets 0).
 */
export const StarRating = ({
    value,
    onRate,
    disabled = false,
    size = 20
}: {
    value: number;
    onRate: (value: number) => void;
    disabled?: boolean;
    size?: number;
}) => {
    const [hover, setHover] = useState<number | null>(null);
    const display = hover ?? value;

    return (
        <div className="flex items-center gap-1.5">
            <div
                className="flex items-center gap-0.5"
                onMouseLeave={() => setHover(null)}
                role="slider"
                aria-label="Rating"
                aria-valuemin={0}
                aria-valuemax={10}
                aria-valuenow={value}
            >
                {Array.from({ length: 10 }, (_, idx) => {
                    const star = idx + 1;
                    return (
                        <button
                            key={star}
                            type="button"
                            disabled={disabled}
                            aria-label={`Rate ${star} out of 10`}
                            className="cursor-pointer disabled:cursor-default"
                            onMouseEnter={() => !disabled && setHover(star)}
                            onClick={() => onRate(star === value ? 0 : star)}
                        >
                            <Star
                                size={size}
                                className={cn(
                                    display >= star
                                        ? "fill-amber-400 text-amber-400"
                                        : "text-muted-foreground/35"
                                )}
                            />
                        </button>
                    );
                })}
            </div>
            <span
                className={cn(
                    "w-11 text-right text-xs tabular-nums",
                    display > 0 ? "font-medium text-foreground" : "text-muted-foreground/60"
                )}
            >
                {display > 0 ? `${display}/10` : "Rate"}
            </span>
        </div>
    );
};
