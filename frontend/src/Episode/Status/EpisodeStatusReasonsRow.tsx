import React from 'react';
import Column from 'Components/Table/Column';
import useEpisode, { EpisodeEntity } from 'Episode/useEpisode';
import { useGetEpisodeStatus } from './ImportStatusProvider';
import { PackReference } from './StatusReasons';
import StatusReasonsRow from './StatusReasonsRow';

interface EpisodeStatusReasonsRowProps {
  episodeId: number;
  episodeEntity?: EpisodeEntity;
  columns: Column[];
  hasSelectColumn?: boolean;
  packReference?: PackReference;
}

function EpisodeStatusReasonsRow({
  episodeId,
  episodeEntity = 'episodes',
  columns,
  hasSelectColumn = false,
  packReference = 'seriesPage',
}: EpisodeStatusReasonsRowProps) {
  const episode = useEpisode(episodeId, episodeEntity);
  const getEpisodeStatus = useGetEpisodeStatus();
  const status = episode ? getEpisodeStatus(episode) : undefined;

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
