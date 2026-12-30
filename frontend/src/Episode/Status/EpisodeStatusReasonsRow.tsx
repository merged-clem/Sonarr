import React from 'react';
import Column from 'Components/Table/Column';
import TableRow from 'Components/Table/TableRow';
import useEpisode, { EpisodeEntity } from 'Episode/useEpisode';
import { useGetEpisodeStatus } from './ImportStatusProvider';
import StatusReasons, { PackReference } from './StatusReasons';
import styles from './EpisodeStatusReasonsRow.module.css';

interface EpisodeStatusReasonsRowProps {
  episodeId: number;
  episodeEntity?: EpisodeEntity;
  columns: Column[];
  hasSelectColumn?: boolean;
  packReference?: PackReference;
}

// Full width row below the episode, reasons are too long for the status column
function EpisodeStatusReasonsRow({
  episodeId,
  episodeEntity = 'episodes',
  columns,
  hasSelectColumn = false,
  packReference = 'seriesPage',
}: EpisodeStatusReasonsRowProps) {
  const episode = useEpisode(episodeId, episodeEntity);
  const getEpisodeStatus = useGetEpisodeStatus();
  const reasons = episode ? getEpisodeStatus(episode).reasons : [];

  if (!reasons.length) {
    return null;
  }

  const columnCount =
    columns.filter((column) => column.isVisible).length +
    (hasSelectColumn ? 1 : 0);

  return (
    <TableRow>
      <td className={styles.cell} colSpan={columnCount}>
        <StatusReasons
          className={styles.reasons}
          reasons={reasons}
          packReference={packReference}
        />
      </td>
    </TableRow>
  );
}

export default EpisodeStatusReasonsRow;
