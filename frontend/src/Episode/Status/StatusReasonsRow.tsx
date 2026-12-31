import React from 'react';
import Column from 'Components/Table/Column';
import TableRow from 'Components/Table/TableRow';
import DownloadStatus from './DownloadStatus';
import { QueueItemStatus } from './getQueueItemStatus';
import StatusReasons, {
  PackReference,
  StatusReasonItem,
} from './StatusReasons';
import styles from './StatusReasonsRow.module.css';

interface StatusReasonsRowProps {
  reasons: StatusReasonItem[];
  columns: Column[];
  hasSelectColumn?: boolean;
  packReference?: PackReference;
  collapsedCount?: number;
  // The status in the row above, repeated where small screens scroll it out of view
  queueStatus?: QueueItemStatus;
}

// Full width row below another one, reasons are too long for the status column
function StatusReasonsRow({
  reasons,
  columns,
  hasSelectColumn = false,
  packReference,
  collapsedCount,
  queueStatus,
}: StatusReasonsRowProps) {
  // Without the status column the reasons are the only thing left to say it
  const hasStatusColumn = columns.some(
    (column) => column.name === 'status' && column.isVisible
  );
  const shownReasons = hasStatusColumn
    ? reasons.filter((reason) => !reason.isInStatus)
    : reasons;

  if (!shownReasons.length && !queueStatus) {
    return null;
  }

  const columnCount =
    columns.filter((column) => column.isVisible).length +
    (hasSelectColumn ? 1 : 0);

  return (
    <TableRow
      className={shownReasons.length ? undefined : styles.smallScreenOnly}
    >
      <td className={styles.cell} colSpan={columnCount}>
        {queueStatus ? (
          <div className={styles.status}>
            <DownloadStatus status={queueStatus} />
          </div>
        ) : null}

        {shownReasons.length ? (
          <StatusReasons
            className={styles.reasons}
            reasons={shownReasons}
            packReference={packReference}
            collapsedCount={collapsedCount}
          />
        ) : null}
      </td>
    </TableRow>
  );
}

export default StatusReasonsRow;
