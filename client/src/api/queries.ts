import {
    keepPreviousData,
    useInfiniteQuery,
    useMutation,
    useQuery,
    useQueryClient,
    type InfiniteData
} from "@tanstack/react-query";
import { toast } from "sonner";
import { api } from "@/lib/api";
import {
    DashboardSchema,
    GlobalSettingsSchema,
    HistorySchema,
    ShowsResponseSchema,
    UserSettingsSchema,
    WhoamiSchema,
    type GlobalSettings,
    type Settings,
    type ShowsResponse
} from "@/lib/schemas";

export const useWhoami = () =>
    useQuery({
        queryKey: ["whoami"],
        queryFn: async () => WhoamiSchema.parse((await api.get("/api/v3/User/Current")).data),
        staleTime: Infinity
    });

export const useDashboard = () =>
    useQuery({
        queryKey: ["dashboard"],
        queryFn: async () => DashboardSchema.parse((await api.get("/api/dashboard")).data)
    });

export const useUserSettings = () =>
    useQuery({
        queryKey: ["userSettings"],
        queryFn: async () => UserSettingsSchema.parse((await api.get("/api/user/settings")).data)
    });

export const useHistory = (limit?: number) =>
    useQuery({
        queryKey: ["history", limit ?? null],
        queryFn: async () =>
            HistorySchema.parse((await api.get("/api/history", { params: { limit } })).data),
        placeholderData: keepPreviousData
    });

export const useGlobalSettings = (enabled: boolean) =>
    useQuery({
        queryKey: ["globalSettings"],
        enabled,
        queryFn: async () =>
            GlobalSettingsSchema.parse((await api.get("/api/global-settings")).data)
    });

export const useSaveSettings = () => {
    const qc = useQueryClient();
    return useMutation({
        mutationFn: async (settings: Settings) => {
            await api.post("/Settings", {
                UpdateNsfw: settings.updateNsfw,
                EnableAutoSync: settings.enableAutoSync,
                SyncOnlyCompleted: settings.syncOnlyCompleted,
                SetStartDateFromAnyEpisode: settings.setStartDateFromAnyEpisode,
                EnableRewatchDetection: settings.enableRewatchDetection,
                AllowRollback: settings.allowRollback,
                TitleMatchThreshold: settings.titleMatchThreshold,
                UseFuzzyMatching: settings.useFuzzyMatching,
                SyncDelaySeconds: settings.syncDelaySeconds,
                EnableDebugLogging: settings.enableDebugLogging
            });
        },
        onSuccess: () => qc.invalidateQueries({ queryKey: ["userSettings"] }),
        onError: () => toast.error("Failed to save settings")
    });
};

export const useSaveGlobalSettings = () => {
    const qc = useQueryClient();
    return useMutation({
        mutationFn: async (creds: GlobalSettings) => {
            const { data } = await api.post("/api/global-settings", {
                MalClientId: creds.malClientId,
                MalClientSecret: creds.malClientSecret,
                AniListClientId: creds.aniListClientId,
                AniListClientSecret: creds.aniListClientSecret
            });
            return data as { success: boolean; reAuthRequired: boolean };
        },
        onSuccess: () => {
            qc.invalidateQueries({ queryKey: ["globalSettings"] });
            qc.invalidateQueries({ queryKey: ["dashboard"] });
            qc.invalidateQueries({ queryKey: ["userSettings"] });
        }
    });
};

export const useDisconnect = () => {
    const qc = useQueryClient();
    return useMutation({
        mutationFn: async (provider: string) => {
            await api.post("/Logout", null, { params: { provider } });
        },
        onSuccess: () => {
            qc.invalidateQueries({ queryKey: ["dashboard"] });
            qc.invalidateQueries({ queryKey: ["userSettings"] });
        },
        onError: () => toast.error("Failed to disconnect")
    });
};

export const useShows = (search: string, sort: string, order: string) =>
    useInfiniteQuery({
        queryKey: ["shows", search, sort, order],
        queryFn: async ({ pageParam }) =>
            ShowsResponseSchema.parse(
                (
                    await api.get("/api/series", {
                        params: {
                            page: pageParam,
                            pageSize: 50,
                            search: search || undefined,
                            sort,
                            order
                        }
                    })
                ).data
            ),
        initialPageParam: 1,
        getNextPageParam: (last) =>
            last.page * last.pageSize < last.total ? last.page + 1 : undefined
    });

export const useRateShow = () => {
    const qc = useQueryClient();
    return useMutation({
        mutationFn: async ({ seriesId, rating }: { seriesId: number; rating: number }) => {
            const { data } = await api.post(`/api/series/${seriesId}/rate`, { Rating: rating });
            return data as { success: boolean; rating: number };
        },
        // Optimistically reflect the new rating across every loaded "shows" page so the
        // stars stick instantly; the actual provider sync happens async via Shoko's event.
        onMutate: async ({ seriesId, rating }) => {
            await qc.cancelQueries({ queryKey: ["shows"] });
            const snapshots = qc.getQueriesData<InfiniteData<ShowsResponse>>({
                queryKey: ["shows"]
            });
            qc.setQueriesData<InfiniteData<ShowsResponse>>({ queryKey: ["shows"] }, (old) =>
                old
                    ? {
                          ...old,
                          pages: old.pages.map((pg) => ({
                              ...pg,
                              series: pg.series.map((s) =>
                                  s.seriesId === seriesId ? { ...s, rating } : s
                              )
                          }))
                      }
                    : old
            );
            return { snapshots };
        },
        onError: (_err, _vars, ctx) => {
            ctx?.snapshots?.forEach(([key, data]) => qc.setQueryData(key, data));
            toast.error("Failed to save rating");
        },
        onSuccess: () => toast.success("Rating saved, syncing to your providers")
    });
};

export const buildAuthorizeUrl = async (provider: string): Promise<string> => {
    const { data } = await api.get("/buildAuthorizeRequestUrl", {
        params: { provider, baseUrl: window.location.origin },
        responseType: "text"
    });
    return data as string;
};
