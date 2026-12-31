import React from 'react';
import TableRowCell from 'Components/Table/Cells/TableRowCell';
import DownloadStatus from 'Episode/Status/DownloadStatus';
import { QueueItemStatus } from 'Episode/Status/getQueueItemStatus';
import styles from './QueueStatusCell.module.css';

interface QueueStatusCellProps {
  status: QueueItemStatus;
}

function QueueStatusCell({ status }: QueueStatusCellProps) {
  return (
    <TableRowCell className={styles.status}>
      <DownloadStatus status={status} />
    </TableRowCell>
  );
}

export default QueueStatusCell;
