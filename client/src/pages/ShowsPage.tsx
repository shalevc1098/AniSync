import { useEffect, useState } from "react";
import { AlertTriangle, ArrowDown, ArrowUp, Search } from "lucide-react";
import { useRateShow, useShows } from "@/api/queries";
import { useAuthStore } from "@/store/auth";
import { imageUrl } from "@/lib/images";
import { cn } from "@/lib/utils";
import { ProviderBadge } from "@/components/provider-badge";
import { StarRating } from "@/components/star-rating";
import { Alert, AlertDescription } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Input } from "@/components/ui/input";
import { Skeleton } from "@/components/ui/skeleton";

const SORTS = [
    { key: "title", label: "Title", defaultOrder: "asc" },
    { key: "rating", label: "Rating", defaultOrder: "desc" },
    { key: "added", label: "Date added", defaultOrder: "desc" },
    { key: "watched", label: "Last watched", defaultOrder: "desc" }
] as const;

const ShowsPage = () => {
    const [searchInput, setSearchInput] = useState("");
    const [search, setSearch] = useState("");
    const [sort, setSort] = useState<string>("title");
    const [order, setOrder] = useState<string>("asc");
    const apiKey = useAuthStore((s) => s.apiKey);

    useEffect(() => {
        const t = setTimeout(() => setSearch(searchInput.trim()), 300);
        return () => clearTimeout(t);
    }, [searchInput]);

    // Clicking the active field flips direction; a new field starts on its natural order.
    const changeSort = (key: string, defaultOrder: string) => {
        if (sort === key) setOrder((o) => (o === "asc" ? "desc" : "asc"));
        else {
            setSort(key);
            setOrder(defaultOrder);
        }
    };

    const { data, isLoading, isError, fetchNextPage, hasNextPage, isFetchingNextPage } = useShows(
        search,
        sort,
        order
    );
    const rate = useRateShow();

    const shows = data?.pages.flatMap((p) => p.series) ?? [];
    const providers = data?.pages[0]?.providers;
    const total = data?.pages[0]?.total ?? 0;
    const syncTargets = providers
        ? [
              ...(providers.aniList.connected ? ["AniList"] : []),
              ...(providers.mal.connected ? ["Mal"] : [])
          ]
        : [];

    return (
        <div className="mx-auto max-w-6xl space-y-6">
            <div className="flex flex-col gap-3 sm:flex-row sm:items-end sm:justify-between">
                <div>
                    <h1 className="text-2xl font-semibold tracking-tight">Shows</h1>
                    {syncTargets.length > 0 ? (
                        <div className="mt-1.5 flex flex-wrap items-center gap-1.5 text-xs text-muted-foreground">
                            <span>Ratings sync to</span>
                            {syncTargets.map((p) => (
                                <ProviderBadge key={p} provider={p} />
                            ))}
                            {total > 0 && <span className="ml-1">· {total} shows</span>}
                        </div>
                    ) : (
                        <p className="mt-1.5 text-xs text-muted-foreground">
                            Connect a provider to sync your ratings.
                        </p>
                    )}
                </div>
                <div className="flex flex-col gap-2 sm:items-end">
                    <div className="relative sm:w-72">
                        <Search className="absolute left-2.5 top-1/2 size-4 -translate-y-1/2 text-muted-foreground" />
                        <Input
                            value={searchInput}
                            onChange={(e) => setSearchInput(e.target.value)}
                            placeholder="Search shows…"
                            className="pl-8"
                        />
                    </div>
                    <div className="flex items-center gap-1">
                        <span className="mr-1 text-xs text-muted-foreground">Sort</span>
                        {SORTS.map((s) => {
                            const active = sort === s.key;
                            return (
                                <Button
                                    key={s.key}
                                    variant={active ? "secondary" : "ghost"}
                                    size="sm"
                                    className={cn("h-7 gap-1 px-2 text-xs", !active && "text-muted-foreground")}
                                    onClick={() => changeSort(s.key, s.defaultOrder)}
                                >
                                    {s.label}
                                    {active &&
                                        (order === "asc" ? (
                                            <ArrowUp className="size-3" />
                                        ) : (
                                            <ArrowDown className="size-3" />
                                        ))}
                                </Button>
                            );
                        })}
                    </div>
                </div>
            </div>

            {isLoading && (
                <div className="grid gap-x-6 gap-y-1 lg:grid-cols-2">
                    {Array.from({ length: 12 }).map((_, i) => (
                        <Skeleton key={i} className="h-20 w-full" />
                    ))}
                </div>
            )}

            {!isLoading && isError && (
                <Alert variant="destructive">
                    <AlertTriangle />
                    <AlertDescription>
                        Couldn't load your shows. Log in to Shoko Server and try again.
                    </AlertDescription>
                </Alert>
            )}

            {!isLoading && !isError && shows.length === 0 && (
                <Card>
                    <CardContent className="py-10 text-center text-sm text-muted-foreground">
                        {search
                            ? "No shows match your search."
                            : "No shows found in your Shoko library."}
                    </CardContent>
                </Card>
            )}

            {!isLoading && !isError && shows.length > 0 && (
                <>
                    <div className="grid gap-x-6 gap-y-0.5 lg:grid-cols-2">
                        {shows.map((show) => {
                            const src = imageUrl(show.poster, apiKey);
                            return (
                                <div
                                    key={show.seriesId}
                                    className="flex items-center gap-3 rounded-lg px-2 py-2 transition-colors hover:bg-muted/50"
                                >
                                    {src ? (
                                        <img
                                            src={src}
                                            alt=""
                                            loading="lazy"
                                            className="aspect-[2/3] w-12 shrink-0 rounded-md object-cover ring-1 ring-foreground/10"
                                        />
                                    ) : (
                                        <div className="aspect-[2/3] w-12 shrink-0 rounded-md bg-muted" />
                                    )}
                                    <div className="flex min-w-0 flex-1 flex-col gap-1.5 sm:flex-row sm:items-center sm:justify-between sm:gap-3">
                                        <span className="min-w-0 truncate text-sm font-medium">
                                            {show.title}
                                        </span>
                                        <div className="shrink-0">
                                            <StarRating
                                                value={show.rating}
                                                disabled={
                                                    rate.isPending &&
                                                    rate.variables?.seriesId === show.seriesId
                                                }
                                                onRate={(rating) =>
                                                    rate.mutate({
                                                        seriesId: show.seriesId,
                                                        rating
                                                    })
                                                }
                                            />
                                        </div>
                                    </div>
                                </div>
                            );
                        })}
                    </div>

                    {hasNextPage && (
                        <div className="flex justify-center pt-2">
                            <Button
                                variant="outline"
                                onClick={() => fetchNextPage()}
                                disabled={isFetchingNextPage}
                            >
                                {isFetchingNextPage
                                    ? "Loading…"
                                    : `Load more (${shows.length} of ${total})`}
                            </Button>
                        </div>
                    )}
                </>
            )}
        </div>
    );
};

export default ShowsPage;
