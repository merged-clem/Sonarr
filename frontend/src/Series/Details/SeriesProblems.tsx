import React, { useCallback, useMemo, useState } from 'react';
import { useQueueDetails } from 'Activity/Queue/Details/QueueDetailsProvider';
import Alert from 'Components/Alert';
import Link from 'Components/Link/Link';
import DownloadMatchPanel from 'DownloadMatch/DownloadMatchPanel';
import {
  getFileReason,
  getQueueReason,
  StatusReason,
} from 'Episode/Status/getEpisodeStatus';
import {
  useGetEpisodeStatus,
  useImportStatus,
} from 'Episode/Status/ImportStatusProvider';
import StatusReasons from 'Episode/Status/StatusReasons';
import useEpisodes from 'Episode/useEpisodes';
import { kinds } from 'Helpers/Props';
import translate from 'Utilities/String/translate';
import styles from './SeriesProblems.module.css';

const MAX_COLLAPSED = 5;

interface SeriesProblemsProps {
  seriesId: number;
}

// Problems that can't be shown with an episode, because Sonarr doesn't know which episode they are about
function SeriesProblems({ seriesId }: SeriesProblemsProps) {
  const { files, isFilesError } = useImportStatus();
  const getEpisodeStatus = useGetEpisodeStatus();
  const queue = useQueueDetails();
  const { data: episodes } = useEpisodes({ seriesId });
  const [isShowingAll, setIsShowingAll] = useState(false);

  const handleShowAllPress = useCallback(() => setIsShowingAll(true), []);

  const hasUnimportedEpisodes = useMemo(
    () =>
      episodes.some((episode) => {
        if (episode.episodeFileId) {
          return false;
        }

        const { isMissing, reasons } = getEpisodeStatus(episode);

        return (
          isMissing ||
          reasons.some(
            (reason) =>
              reason.isProblem ||
              reason.isDownloadKnown ||
              reason.canCheckDownloads
          )
        );
      }),
    [episodes, getEpisodeStatus]
  );

  const reasons = useMemo(() => {
    const episodeIds = new Set(episodes.map((e) => e.id));
    const isUnmatched = (item: { episodeIds: number[] }) =>
      !item.episodeIds.some((id) => episodeIds.has(id));

    return [
      ...queue
        .filter(
          (item) =>
            item.trackedDownloadState !== 'imported' && isUnmatched(item)
        )
        .map(getQueueReason)
        .filter((reason): reason is StatusReason => !!reason),
      ...(files?.unimportedFiles.filter(isUnmatched).map(getFileReason) ?? []),
    ];
  }, [episodes, files, queue]);

  const visibleReasons = isShowingAll
    ? reasons
    : reasons.slice(0, MAX_COLLAPSED);
  const hiddenCount = reasons.length - visibleReasons.length;
  const path = files?.rootFolderPath ?? '';

  return (
    <>
      {files?.scanSkippedReason ? (
        <Alert className={styles.alert} kind={kinds.DANGER}>
          {files.scanSkippedReason === 'rootFolderIsEmpty'
            ? translate('SeriesScanRootFolderEmpty', { path })
            : translate('SeriesScanRootFolderMissing', { path })}
        </Alert>
      ) : null}

      {isFilesError ? (
        <Alert className={styles.alert} kind={kinds.WARNING}>
          {translate('UnimportedFilesLoadError')}
        </Alert>
      ) : null}

      {reasons.length ? (
        <section className={styles.problems}>
          <div className={styles.title}>
            {translate('ProblemsWithoutEpisode')}
          </div>

          <StatusReasons reasons={visibleReasons} />

          {hiddenCount ? (
            <Link className={styles.showAll} onPress={handleShowAllPress}>
              {translate('ShowCountMore', { count: hiddenCount })}
            </Link>
          ) : null}
        </section>
      ) : null}

      {hasUnimportedEpisodes ? (
        <DownloadMatchPanel seriesId={seriesId} />
      ) : null}
    </>
  );
}

export default SeriesProblems;
