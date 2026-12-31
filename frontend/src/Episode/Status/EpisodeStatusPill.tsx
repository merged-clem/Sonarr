import classNames from 'classnames';
import React, { ReactNode, useMemo } from 'react';
import Icon from 'Components/Icon';
import ProgressLabel from 'Components/ProgressLabel';
import Popover from 'Components/Tooltip/Popover';
import { useReviewDownloadMatches } from 'DownloadMatch/ReviewDownloadMatchesButton';
import { icons } from 'Helpers/Props';
import translate from 'Utilities/String/translate';
import DownloadStatus from './DownloadStatus';
import { EpisodeStatusInfo } from './getEpisodeStatus';
import StatusReasons from './StatusReasons';
import styles from './EpisodeStatusPill.module.css';

// The status column can be scrolled out of view on small screens, what is going on is repeated under the row
export function isRepeatedUnderRow({
  queueStatus,
  reasons,
}: EpisodeStatusInfo) {
  return (
    !!queueStatus ||
    reasons.some(
      (reason) =>
        reason.isProblem || reason.importEpisodeId || reason.canCheckDownloads
    )
  );
}

interface EpisodeStatusPillProps {
  episodeId: number;
  status: EpisodeStatusInfo;
  isRepeatedBelow: boolean;
  // Stands in for the status label, the quality of a downloaded episode
  children?: ReactNode;
}

// A status pill that opens everything there is to say about the episode, including what can be done about it
function EpisodeStatusPill({
  episodeId,
  status,
  isRepeatedBelow,
  children,
}: EpisodeStatusPillProps) {
  const { label, kind, progress, queueStatus, reasons } = status;
  const episodeIds = useMemo(() => [episodeId], [episodeId]);
  // Outside of the popover, which closes when the modal takes focus
  const { openReview, isReviewOpen, modal } =
    useReviewDownloadMatches(episodeIds);

  // The details of a download already have its messages
  const shownReasons = queueStatus
    ? reasons.filter((reason) => !reason.isStatusDownload)
    : reasons;

  const details = shownReasons.length ? (
    <StatusReasons
      reasons={shownReasons}
      packReference="season"
      isInPopover={true}
      onReviewPress={openReview}
    />
  ) : null;

  const plain = children ?? (
    <ProgressLabel kind={kind} progress={progress}>
      {label}
    </ProgressLabel>
  );

  let pill = plain;

  if (queueStatus && !children) {
    pill = (
      <DownloadStatus
        status={queueStatus}
        isRepeatedBelow={isRepeatedBelow}
        isDetailsHidden={isReviewOpen}
      >
        {details}
      </DownloadStatus>
    );
  } else if (details) {
    // The quality of a file says nothing about something being wrong
    const icon = (
      <Icon
        className={styles.icon}
        name={
          children && reasons.some((reason) => reason.isProblem)
            ? icons.WARNING
            : icons.INFO
        }
        size={11}
      />
    );

    pill = (
      <Popover
        className={classNames(isRepeatedBelow && styles.repeatedBelow)}
        anchor={
          children ? (
            <>
              {children}
              {icon}
            </>
          ) : (
            <ProgressLabel kind={kind} progress={progress} interactive={true}>
              {label}
              {icon}
            </ProgressLabel>
          )
        }
        title={label}
        body={<div className={styles.details}>{details}</div>}
        accessibleLabel={translate('DownloadStatusDetails', { status: label })}
        contentRole="dialog"
        position="bottom"
        isDisabled={isReviewOpen}
      />
    );
  }

  return (
    <>
      {pill}
      {modal}
    </>
  );
}

export default EpisodeStatusPill;
