import React from 'react';
import ProgressLabel from 'Components/ProgressLabel';
import TableRowCell from 'Components/Table/Cells/TableRowCell';
import { StatusKind } from 'Episode/Status/episodeDisplayStatus';
import styles from './QueueStatusCell.module.css';

interface QueueStatusCellProps {
  label: string;
  kind: StatusKind;
  progress?: number;
}

function QueueStatusCell({ label, kind, progress }: QueueStatusCellProps) {
  return (
    <TableRowCell className={styles.status}>
      <ProgressLabel kind={kind} progress={progress}>
        {label}
      </ProgressLabel>
    </TableRowCell>
  );
}

export default QueueStatusCell;
