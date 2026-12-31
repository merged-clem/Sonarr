import classNames from 'classnames';
import React, { ReactNode } from 'react';
import Icon from 'Components/Icon';
import ProgressLabel from 'Components/ProgressLabel';
import Popover from 'Components/Tooltip/Popover';
import { icons } from 'Helpers/Props';
import translate from 'Utilities/String/translate';
import DownloadStageBar from './DownloadStageBar';
import { QueueItemStatus } from './getQueueItemStatus';
import styles from './DownloadStatus.module.css';

interface DownloadStatusProps {
  status: QueueItemStatus;
  // Set in a table cell that has the status repeated under its row on narrow screens
  isRepeatedBelow?: boolean;
  // Shown with the details of the download
  children?: ReactNode;
  isDetailsHidden?: boolean;
}

function DownloadStatusDetails({
  status,
  children,
}: Pick<DownloadStatusProps, 'status' | 'children'>) {
  const { releaseTitle, messages, stage } = status;

  return (
    <div className={styles.details}>
      <div className={styles.release}>{releaseTitle}</div>

      {messages.map(({ title, messages: lines }, index) => (
        <div key={index}>
          {title ? <div className={styles.file}>{title}</div> : null}

          {lines.map((line, lineIndex) => (
            <div key={lineIndex}>{line}</div>
          ))}
        </div>
      ))}

      {children}

      {stage ? (
        <ol
          className={styles.stageList}
          aria-label={translate('DownloadStages')}
        >
          {stage.stages.map((name) => (
            <li
              key={name}
              aria-current={name === stage.current ? 'step' : undefined}
            >
              {translate(`DownloadStage${name}`)}
            </li>
          ))}
        </ol>
      ) : null}
    </div>
  );
}

// The status of a download in the queue: a pill that opens the details, and the stage it is in
function DownloadStatus({
  status,
  isRepeatedBelow,
  children,
  isDetailsHidden,
}: DownloadStatusProps) {
  const { label, kind, isProblem, progress, stage } = status;

  return (
    <span
      className={classNames(
        styles.downloadStatus,
        isRepeatedBelow && styles.repeatedBelow
      )}
    >
      <Popover
        anchor={
          <ProgressLabel kind={kind} progress={progress} interactive={true}>
            {label}
            <Icon name={icons.INFO} size={11} />
          </ProgressLabel>
        }
        title={label}
        body={
          <DownloadStatusDetails status={status}>
            {children}
          </DownloadStatusDetails>
        }
        accessibleLabel={translate('DownloadStatusDetails', { status: label })}
        contentRole="dialog"
        position="bottom"
        isDisabled={isDetailsHidden}
      />

      {stage ? (
        <DownloadStageBar
          stage={stage}
          kind={kind}
          isProblem={isProblem}
          progress={progress}
        />
      ) : null}
    </span>
  );
}

export default DownloadStatus;
