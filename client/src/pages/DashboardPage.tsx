import { Link } from "react-router-dom";
import {
    AlertTriangle,
    CircleCheck,
    CircleX,
    Clock,
    Inbox,
    Library,
    ListChecks,
    RefreshCw
} from "lucide-react";
import { useDashboard, useHistory } from "@/api/queries";
import { useAuthStore } from "@/store/auth";
import { useNow } from "@/hooks/use-now";
import { groupHistory } from "@/lib/history";
import { imageUrl } from "@/lib/images";
import type { ProviderStatus } from "@/lib/schemas";
import { formatLastSync, formatRelative } from "@/lib/format";
import { ProviderCard } from "@/components/provider-card";
import { ProviderStatusChip } from "@/components/provider-status-chip";
import { ProviderBadge } from "@/components/provider-badge";
import { StatCard } from "@/components/stat-card";
import { Alert, AlertDescription } from "@/components/ui/alert";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { Skeleton } from "@/components/ui/skeleton";

const RecentActivity = () => {
    const { data, isLoading, isError } = useHistory(20);
    const apiKey = useAuthStore((s) => s.apiKey);
    const groups = data ? groupHistory(data.history).slice(0, 6) : [];

    return (
        <Card>
            <CardHeader>
                <CardTitle className="text-base">Recent activity</CardTitle>
            </CardHeader>
            <CardContent className="space-y-1">
                {isLoading && <Skeleton className="h-40 w-full" />}
                {!isLoading && isError && (
                    <p className="py-8 text-center text-sm text-destructive">
                        Couldn't load recent activity.
                    </p>
                )}
                {!isLoading && !isError && (!data || data.history.length === 0) && (
                    <div className="flex flex-col items-center gap-2 py-8 text-muted-foreground">
                        <Inbox className="size-7" />
                        <p className="text-sm">No sync activity yet.</p>
                    </div>
                )}
                {groups.map((e, i) => {
                    const src = imageUrl(e.anime_image, apiKey);
                    return (
                        <div
                            key={`${e.timestamp}-${e.anime_title}-${i}`}
                            className="flex items-center gap-3 rounded-lg px-2 py-2 hover:bg-muted/50"
                        >
                            {src ? (
                                <img
                                    src={src}
                                    alt=""
                                    loading="lazy"
                                    className="aspect-video w-20 shrink-0 rounded object-cover"
                                />
                            ) : (
                                <div className="aspect-video w-20 shrink-0 rounded bg-muted" />
                            )}
                            <div className="min-w-0 flex-1">
                                <p className="truncate text-sm font-medium">
                                    {e.anime_title ?? "Unknown"}
                                    {e.episode_number != null && e.episode_number > 0 && (
                                        <span className="font-normal text-muted-foreground">
                                            {" "}
                                            (ep {e.episode_number})
                                        </span>
                                    )}
                                </p>
                                <p className="text-xs text-muted-foreground">
                                    {e.action} {formatRelative(e.timestamp)}
                                </p>
                                <div className="mt-1 flex flex-wrap gap-1">
                                    {e.providers.map((p) => (
                                        <ProviderBadge key={p.name} provider={p.name} />
                                    ))}
                                </div>
                            </div>
                            {e.allSuccess ? (
                                <CircleCheck className="size-4 shrink-0 text-success" />
                            ) : (
                                <CircleX className="size-4 shrink-0 text-destructive" />
                            )}
                        </div>
                    );
                })}
            </CardContent>
        </Card>
    );
};

const DashboardPage = () => {
    const { data, isLoading, isError } = useDashboard();
    useNow();

    if (isLoading) {
        return (
            <div className="space-y-6">
                <div className="grid gap-4 sm:grid-cols-2">
                    <Skeleton className="h-20 w-full" />
                    <Skeleton className="h-20 w-full" />
                </div>
                <div className="grid grid-cols-2 gap-4 lg:grid-cols-4">
                    {Array.from({ length: 4 }).map((_, i) => (
                        <Skeleton key={i} className="h-24 w-full" />
                    ))}
                </div>
                <Skeleton className="h-64 w-full" />
            </div>
        );
    }

    if (isError || !data) {
        return (
            <Alert variant="destructive">
                <AlertTriangle />
                <AlertDescription>
                    Couldn't load the dashboard. Log in to Shoko Server and try again.
                </AlertDescription>
            </Alert>
        );
    }

    const entries = Object.entries(data.providers) as [string, ProviderStatus][];
    const anyConfigured = entries.some(([, p]) => p.configured);
    const connected = entries.filter(([, p]) => p.connected);
    const needsAction = entries.filter(([, p]) => !p.connected);

    return (
        <div className="space-y-8">
            <section className="space-y-3">
                {connected.length > 0 && (
                    <div className="flex flex-wrap gap-2">
                        {connected.map(([key, status]) => (
                            <ProviderStatusChip key={key} providerKey={key} status={status} />
                        ))}
                    </div>
                )}
                {needsAction.length > 0 && (
                    <div className="grid gap-4 sm:grid-cols-2">
                        {needsAction.map(([key, status]) => (
                            <ProviderCard key={key} providerKey={key} status={status} />
                        ))}
                    </div>
                )}
                {!anyConfigured && (
                    <p className="text-sm text-muted-foreground">
                        {data.isAdmin ? (
                            <>
                                Add provider API credentials in{" "}
                                <Link to="/settings" className="font-medium underline">
                                    Settings
                                </Link>{" "}
                                to enable connecting.
                            </>
                        ) : (
                            "Ask an administrator to configure API credentials."
                        )}
                    </p>
                )}
            </section>

            {data.isAuthenticated && (
                <>
                    <section className="grid grid-cols-2 gap-4 lg:grid-cols-4">
                        <StatCard label="Total Anime" value={data.totalAnime} icon={Library} />
                        <StatCard label="Synced" value={data.syncedAnime} icon={ListChecks} />
                        <StatCard
                            label="Last Sync"
                            value={formatLastSync(data.lastSync)}
                            icon={Clock}
                        />
                        <StatCard label="Pending" value={data.pendingUpdates} icon={RefreshCw} />
                    </section>

                    <section>
                        <RecentActivity />
                    </section>
                </>
            )}
        </div>
    );
};

export default DashboardPage;
