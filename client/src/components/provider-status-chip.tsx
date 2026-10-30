import { CircleCheck } from "lucide-react";
import { PROVIDER_LABELS } from "@/lib/format";
import type { ProviderStatus } from "@/lib/schemas";
import aniListLogo from "@/assets/anilist.svg";
import malLogo from "@/assets/mal.svg";

/**
 * Slim, read-only "connected" indicator for the dashboard. Account management
 * (connect/disconnect) lives in Settings via {@link ProviderCard}.
 */
export const ProviderStatusChip = ({
    providerKey,
    status
}: {
    providerKey: string;
    status: ProviderStatus;
}) => {
    const label = PROVIDER_LABELS[providerKey];
    const logo = providerKey === "mal" ? malLogo : aniListLogo;

    return (
        <div className="flex items-center gap-2.5 rounded-lg border bg-card px-3 py-2">
            <img src={logo} alt={label} className="size-6 shrink-0 rounded-md" />
            <div className="flex min-w-0 items-baseline gap-1.5">
                <span className="text-sm font-medium">{label}</span>
                {status.username && (
                    <span className="truncate text-xs text-muted-foreground">
                        {status.username}
                    </span>
                )}
            </div>
            <CircleCheck className="size-4 shrink-0 text-success" />
        </div>
    );
};
