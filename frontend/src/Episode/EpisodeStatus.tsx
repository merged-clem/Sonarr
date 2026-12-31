import React from 'react';
import ProgressLabel from 'Components/ProgressLabel';
import StatusIndicator from 'Components/StatusIndicator';
import DownloadStatus from 'Episode/Status/DownloadStatus';
import { useGetEpisodeStatus } from 'Episode/Status/ImportStatusProvider';
import useEpisode, { EpisodeEntity } from 'Episode/useEpisode';
import { useEpisodeFile } from 'EpisodeFile/EpisodeFileProvider';
import translate from 'Utilities/String/translate';
import EpisodeQuality from './EpisodeQuality';

interface EpisodeStatusProps {
  episodeId: number;
  episodeEntity?: EpisodeEntity;
  episodeFileId: number | undefined;
}

function EpisodeStatus({
  episodeId,
  episodeEntity = 'episodes',
  episodeFileId,
}: EpisodeStatusProps) {
  const episode = useEpisode(episodeId, episodeEntity);
  const getEpisodeStatus = useGetEpisodeStatus();
  const episodeFile = useEpisodeFile(episodeFileId);

  if (!episode) {
    return null;
  }

  const { label, kind, displayStatus, progress, queueStatus } =
    getEpisodeStatus(episode);

  if (episodeFile && displayStatus === 'episodeDownloaded') {
    const title = translate('EpisodeDownloaded');

    return (
      <StatusIndicator label={title}>
        <EpisodeQuality
          quality={episodeFile.quality}
          size={episodeFile.size}
          isCutoffNotMet={episodeFile.qualityCutoffNotMet}
          title={title}
        />
      </StatusIndicator>
    );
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
