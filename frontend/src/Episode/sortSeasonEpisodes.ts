import Episode from 'Episode/Episode';
import { EpisodeStatusInfo } from 'Episode/Status/getEpisodeStatus';
import { EpisodeFile } from 'EpisodeFile/EpisodeFile';
import { sortDirections } from 'Helpers/Props';
import { SortDirection } from 'Helpers/Props/sortDirections';
import getMediaLanguageNames from 'Language/getMediaLanguageNames';
import { IndexerFlag } from 'Settings/Indexers/useIndexerFlags';
import translate from 'Utilities/String/translate';

const DESCENDING_FIRST_KEYS = new Set([
  'episodeNumber',
  'airDateUtc',
  'runtime',
  'size',
  'customFormatScore',
]);

const collator = new Intl.Collator(undefined, {
  numeric: true,
  sensitivity: 'base',
});

export function getDefaultEpisodeSortDirection(sortKey: string): SortDirection {
  return DESCENDING_FIRST_KEYS.has(sortKey)
    ? sortDirections.DESCENDING
    : sortDirections.ASCENDING;
}

export interface SortSeasonEpisodesOptions {
  sortKey: string;
  sortDirection: SortDirection;
  episodeFileById: ReadonlyMap<number, EpisodeFile>;
  getEpisodeStatus: (episode: Episode) => EpisodeStatusInfo;
  getLanguageName: (code: string) => string;
  allIndexerFlags: readonly IndexerFlag[];
}

function getSortValue(
  episode: Episode,
  {
    sortKey,
    episodeFileById,
    getEpisodeStatus,
    getLanguageName,
    allIndexerFlags,
  }: SortSeasonEpisodesOptions
): string | number | null {
  const file = episode.episodeFileId
    ? episodeFileById.get(episode.episodeFileId)
    : undefined;

  switch (sortKey) {
    case 'episodeNumber':
      return episode.episodeNumber;

    case 'title':
      return episode.title || null;

    case 'path':
      return file?.path || null;

    case 'relativePath':
      return file?.relativePath || null;

    case 'airDateUtc': {
      if (!episode.airDateUtc) {
        return null;
      }

      const timestamp = Date.parse(episode.airDateUtc);

      return Number.isNaN(timestamp) ? null : timestamp;
    }

    case 'runtime':
      return episode.runtime || null;

    case 'languages': {
      const languages = file?.languages;

      if (!languages?.length) {
        return null;
      }

      if (languages.length === 1) {
        return languages[0].name;
      }

      return `${translate('MultiLanguages')} ${languages
        .map((language) => language.name)
        .join(', ')}`;
    }

    case 'audioInfo': {
      const stream = file?.mediaInfo?.audioStreams?.[0];

      if (!stream) {
        return null;
      }

      const parts = [
        stream.codec || '',
        stream.channels ? stream.channels.toFixed(1) : '',
      ].filter(Boolean);

      return parts.length ? parts.join(' - ') : null;
    }

    case 'videoCodec':
      return file?.mediaInfo?.videoCodec || null;

    case 'videoDynamicRangeType':
      return file?.mediaInfo?.videoDynamicRangeType || null;

    case 'audioLanguages': {
      const streams = file?.mediaInfo?.audioStreams;

      if (!streams?.length) {
        return null;
      }

      return getMediaLanguageNames(
        streams.map(({ language }) => language),
        getLanguageName
      ).join(', ');
    }

    case 'subtitleLanguages': {
      const streams = file?.mediaInfo?.subtitleStreams;

      if (!streams?.length) {
        return null;
      }

      return getMediaLanguageNames(
        streams.map(({ language }) => language),
        getLanguageName
      ).join(', ');
    }

    case 'size':
      return file?.size || null;

    case 'releaseGroup':
      return file?.releaseGroup || null;

    case 'customFormats': {
      const formats = file?.customFormats;

      return formats?.length ? formats.map((f) => f.name).join(', ') : null;
    }

    case 'customFormatScore': {
      if (!file) {
        return null;
      }

      const score = file.customFormatScore ?? 0;

      if (score === 0 && !file.customFormats?.length) {
        return null;
      }

      return score;
    }

    case 'indexerFlags': {
      const flags = file?.indexerFlags;

      if (!flags) {
        return null;
      }

      const names = allIndexerFlags
        // eslint-disable-next-line no-bitwise
        .filter((item) => (flags & item.id) === item.id)
        .map((item) => item.name);

      return names.length ? names.join(', ') : String(flags);
    }

    case 'status': {
      const { label, displayStatus } = getEpisodeStatus(episode);

      // Downloaded episodes show their quality instead of the status
      if (
        displayStatus === 'episodeDownloaded' &&
        file?.quality?.quality?.name
      ) {
        return file.quality.quality.name;
      }

      return label;
    }

    default:
      return episode.episodeNumber;
  }
}

function sortSeasonEpisodes(
  episodes: Episode[],
  options: SortSeasonEpisodesOptions
): Episode[] {
  const direction = options.sortDirection === sortDirections.ASCENDING ? 1 : -1;

  return episodes
    .map((episode) => ({
      episode,
      value: getSortValue(episode, options),
    }))
    .sort((a, b) => {
      if (a.value === null && b.value === null) {
        return b.episode.episodeNumber - a.episode.episodeNumber;
      }

      if (a.value === null) {
        return 1;
      }

      if (b.value === null) {
        return -1;
      }

      const comparison =
        typeof a.value === 'number' && typeof b.value === 'number'
          ? a.value - b.value
          : collator.compare(String(a.value), String(b.value));

      if (comparison !== 0) {
        return comparison * direction;
      }

      return b.episode.episodeNumber - a.episode.episodeNumber;
    })
    .map(({ episode }) => episode);
}

export default sortSeasonEpisodes;
