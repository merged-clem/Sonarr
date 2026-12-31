import React from 'react';
import Icon from 'Components/Icon';
import Popover from 'Components/Tooltip/Popover';
import DownloadProtocol from 'DownloadClient/DownloadProtocol';
import { EpisodeDisplayStatus } from 'Episode/Status/episodeDisplayStatus';
import { hasQueueProgress } from 'Episode/Status/getQueueItemStatus';
import { icons } from 'Helpers/Props';
import {
  QueueStatusDetail,
  QueueTrackedDownloadState,
  QueueTrackedDownloadStatus,
  StatusMessage,
} from 'typings/Queue';
import translate from 'Utilities/String/translate';
import QueueStatus from './QueueStatus';
import styles from './QueueDetails.module.css';

interface QueueDetailsProps {
  title: string;
  size: number;
  sizeLeft: number;
  estimatedCompletionTime?: string;
  status: string;
  displayStatus: EpisodeDisplayStatus;
  statusDetail?: QueueStatusDetail;
  protocol?: DownloadProtocol;
  trackedDownloadState?: QueueTrackedDownloadState;
  trackedDownloadStatus?: QueueTrackedDownloadStatus;
  statusMessages?: StatusMessage[];
  errorMessage?: string;
  progressBar: React.ReactNode;
}

function QueueDetails(props: QueueDetailsProps) {
  const {
    title,
    size,
    sizeLeft,
    status,
    displayStatus,
    statusDetail,
    protocol,
    trackedDownloadState = 'downloading',
    trackedDownloadStatus = 'ok',
    statusMessages,
    errorMessage,
    progressBar,
  } = props;

  const progress = 100 - (sizeLeft / size) * 100;
  const isPaused = status === 'paused';

  if (hasQueueProgress({ status, trackedDownloadStatus })) {
    const state = isPaused ? translate('Paused') : translate('Downloading');

    if (progress < 5) {
      return (
        <Icon
          name={icons.DOWNLOADING}
          title={`${state} - ${progress.toFixed(1)}% ${title}`}
        />
      );
    }

    return (
      <Popover
        className={styles.progressBarContainer}
        anchor={progressBar!}
        accessibleLabel={`${state} - ${progress.toFixed(1)}% ${title}`}
        title={`${state} - ${progress.toFixed(1)}%`}
        body={<div>{title}</div>}
        position="bottom-start"
      />
    );
  }

  return (
    <QueueStatus
      item={{
        title,
        status,
        displayStatus,
        statusDetail,
        protocol,
        trackedDownloadStatus,
        trackedDownloadState,
        statusMessages,
        errorMessage,
        size,
        sizeLeft,
      }}
    />
  );
}

export default QueueDetails;
