import { keepPreviousData } from '@tanstack/react-query';
import { useContext, useEffect, useMemo } from 'react';
import { useGetEpisodeStatus } from 'Episode/Status/ImportStatusProvider';
import { EpisodeFileContext } from 'EpisodeFile/EpisodeFileProvider';
import useApiQuery from 'Helpers/Hooks/useApiQuery';
import useLanguageName from 'Language/useLanguageName';
import useIndexerFlags from 'Settings/Indexers/useIndexerFlags';
import Episode from './Episode';
import { useEpisodeOptions } from './episodeOptionsStore';
import sortSeasonEpisodes from './sortSeasonEpisodes';
import { setEpisodeQueryKey } from './useEpisode';

const DEFAULT_EPISODES: Episode[] = [];

interface SeriesEpisodes {
  seriesId: number;
}

interface SeasonEpisodes {
  seriesId: number | undefined;
  seasonNumber: number | undefined;
  isSelection: boolean;
}

interface EpisodeIds {
  episodeIds: number[];
}

interface EpisodeFileId {
  episodeFileId: number;
}

export type EpisodeFilter =
  | SeriesEpisodes
  | SeasonEpisodes
  | EpisodeIds
  | EpisodeFileId;

interface UseEpisodesOptions {
  keepPreviousData?: boolean;
}

const useEpisodes = (
  params: EpisodeFilter,
  options: UseEpisodesOptions = {}
) => {
  const setQueryKey = !('isSelection' in params);

  const { isPlaceholderData, queryKey, ...result } = useApiQuery<Episode[]>({
    path: '/episode',
    queryParams:
      'isSelection' in params
        ? {
            seriesId: params.seriesId,
            seasonNumber: params.seasonNumber,
          }
        : { ...params },
    queryOptions: {
      enabled:
        ('seriesId' in params && params.seriesId !== undefined) ||
        ('episodeIds' in params && params.episodeIds?.length > 0) ||
        ('episodeFileId' in params && params.episodeFileId !== undefined),
      placeholderData: options.keepPreviousData ? keepPreviousData : undefined,
    },
  });

  useEffect(() => {
    if (setQueryKey && !isPlaceholderData) {
      setEpisodeQueryKey('episodes', queryKey);
    }
  }, [setQueryKey, isPlaceholderData, queryKey]);

  return {
    ...result,
    isPlaceholderData,
    queryKey,
    data: result.data ?? DEFAULT_EPISODES,
  };
};

export default useEpisodes;

export const useSeasonEpisodes = (seriesId: number, seasonNumber: number) => {
  const { data, ...result } = useEpisodes({ seriesId });
  const { sortKey, sortDirection } = useEpisodeOptions();
  const episodeFiles = useContext(EpisodeFileContext);
  const getEpisodeStatus = useGetEpisodeStatus();
  const getLanguageName = useLanguageName();
  const { data: allIndexerFlags } = useIndexerFlags();

  const episodeFileById = useMemo(
    () => new Map((episodeFiles ?? []).map((file) => [file.id, file])),
    [episodeFiles]
  );

  const seasonEpisodes = useMemo(
    () =>
      sortSeasonEpisodes(
        data.filter((episode) => episode.seasonNumber === seasonNumber),
        {
          sortKey,
          sortDirection,
          episodeFileById,
          getEpisodeStatus,
          getLanguageName,
          allIndexerFlags,
        }
      ),
    [
      data,
      seasonNumber,
      sortKey,
      sortDirection,
      episodeFileById,
      getEpisodeStatus,
      getLanguageName,
      allIndexerFlags,
    ]
  );

  return {
    ...result,
    data: seasonEpisodes,
  };
};
