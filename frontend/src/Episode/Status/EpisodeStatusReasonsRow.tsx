import React from 'react';
import Column from 'Components/Table/Column';
import EpisodeStatus from 'Episode/EpisodeStatus';
import useEpisode, { EpisodeEntity } from 'Episode/useEpisode';
import { isRepeatedUnderRow } from './EpisodeStatusPill';
import { useGetEpisodeStatus } from './ImportStatusProvider';
import { PackReference } from './StatusReasons';
import StatusReasonsRow from './StatusReasonsRow';

interface EpisodeStatusReasonsRowProps {
  episodeId: number;
  episodeEntity?: EpisodeEntity;
  columns: Column[];
  hasSelectColumn?: boolean;
  packReference?: PackReference;
  // Leave the reasons to the status pill, only repeating it for small screens
  isDetailsInPill?: boolean;
}

function EpisodeStatusReasonsRow({
  episodeId,
  episodeEntity = 'episodes',
  columns,
  hasSelectColumn = false,
  packReference = 'seriesPage',
  isDetailsInPill = false,
}: EpisodeStatusReasonsRowProps) {
  const episode = useEpisode(episodeId, episodeEntity);
  const getEpisodeStatus = useGetEpisodeStatus();
  const status = episode ? getEpisodeStatus(episode) : undefined;

  if (isDetailsInPill) {
    return (
      <StatusReasonsRow
        reasons={[]}
        statusPill={
          status && isRepeatedUnderRow(status) ? (
            <EpisodeStatus
              episodeId={episodeId}
              episodeEntity={episodeEntity}
              episodeFileId={episode?.episodeFileId}
              isDetailsInPill={true}
              isUnderRow={true}
            />
          ) : undefined
        }
        columns={columns}
      />
    );
  }

  return (
    <StatusReasonsRow
      reasons={status?.reasons ?? []}
      queueStatus={status?.queueStatus}
      columns={columns}
      hasSelectColumn={hasSelectColumn}
      packReference={packReference}
    />
  );
}

export default EpisodeStatusReasonsRow;
