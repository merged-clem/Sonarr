import React from 'react';
import ProgressLabel from 'Components/ProgressLabel';
import StatusIndicator from 'Components/StatusIndicator';
import DownloadStatus from 'Episode/Status/DownloadStatus';
import EpisodeStatusPill, {
  isRepeatedUnderRow,
} from 'Episode/Status/EpisodeStatusPill';
import { useGetEpisodeStatus } from 'Episode/Status/ImportStatusProvider';
import useEpisode, { EpisodeEntity } from 'Episode/useEpisode';
import { useEpisodeFile } from 'EpisodeFile/EpisodeFileProvider';
import translate from 'Utilities/String/translate';
import EpisodeQuality from './EpisodeQuality';

interface EpisodeStatusProps {
  episodeId: number;
  episodeEntity?: EpisodeEntity;
  episodeFileId: number | undefined;
  // Set where no reasons are shown under the row, the pill has to open them
  isDetailsInPill?: boolean;
  // Set for the copy under the row on small screens
  isUnderRow?: boolean;
}

function EpisodeStatus({
  episodeId,
  episodeEntity = 'episodes',
  episodeFileId,
  isDetailsInPill = false,
  isUnderRow = false,
}: EpisodeStatusProps) {
  const episode = useEpisode(episodeId, episodeEntity);
  const getEpisodeStatus = useGetEpisodeStatus();
  const episodeFile = useEpisodeFile(episodeFileId);

  if (!episode) {
    return null;
  }

  const status = getEpisodeStatus(episode);
  const { label, kind, displayStatus, progress, queueStatus } = status;
  const title = translate('EpisodeDownloaded');
  const quality =
    episodeFile && displayStatus === 'episodeDownloaded' ? (
      <StatusIndicator label={title}>
        <EpisodeQuality
          quality={episodeFile.quality}
          size={episodeFile.size}
          isCutoffNotMet={episodeFile.qualityCutoffNotMet}
          title={title}
        />
      </StatusIndicator>
    ) : undefined;

  if (isDetailsInPill) {
    return (
      <EpisodeStatusPill
        episodeId={episodeId}
        status={status}
        isRepeatedBelow={!isUnderRow && isRepeatedUnderRow(status)}
      >
        {quality}
      </EpisodeStatusPill>
    );
  }

  if (quality) {
    return quality;
  }

  if (queueStatus) {
    return <DownloadStatus status={queueStatus} isRepeatedBelow={true} />;
  }

  return (
    <ProgressLabel kind={kind} progress={progress}>
      {label}
    </ProgressLabel>
  );
}

export default EpisodeStatus;
