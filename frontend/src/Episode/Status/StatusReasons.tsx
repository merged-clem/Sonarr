import classNames from 'classnames';
import React, { ReactNode, useCallback, useMemo, useState } from 'react';
import Button from 'Components/Link/Button';
import Link from 'Components/Link/Link';
import SpinnerIcon from 'Components/SpinnerIcon';
import ReviewDownloadMatchesButton from 'DownloadMatch/ReviewDownloadMatchesButton';
import {
  useCheckDownloads,
  useDownloadMatchStatus,
  useIsCheckingDownloads,
} from 'DownloadMatch/useDownloadMatch';
import { icons, sizes } from 'Helpers/Props';
import { useUiSettingsValues } from 'Settings/UI/useUiSettings';
import { StatusMessage } from 'typings/Queue';
import formatDateTime from 'Utilities/Date/formatDateTime';
import translate from 'Utilities/String/translate';
import DownloadStatus from './DownloadStatus';
import { StatusReason } from './getEpisodeStatus';
import styles from './StatusReasons.module.css';

export interface StatusReasonItem extends StatusReason {
  prefix?: ReactNode;
}

// Where the files of a release with several episodes are listed
export type PackReference = 'season' | 'seriesPage';

interface StatusReasonsProps {
  className?: string;
  reasons: StatusReasonItem[];
  packReference?: PackReference;
  // Set to only show this many messages of a reason until it's expanded
  collapsedCount?: number;
  // In the details of a status pill, which can't open another one or hold a modal
  isInPopover?: boolean;
  onReviewPress?: () => void;
}

// The files of a release with several episodes are listed once, not for every episode of it
function getMessages(
  { episodeCount = 0, messages }: StatusReason,
  packReference: PackReference | undefined
) {
  const generalMessages = messages.filter(({ title }) => !title);

  if (
    !packReference ||
    episodeCount < 2 ||
    generalMessages.length === messages.length
  ) {
    return messages;
  }

  const reference = translate(
    packReference === 'season'
      ? 'ReleaseReasonsUnderSeason'
      : 'ReleaseReasonsOnSeriesPage',
    { count: episodeCount }
  );

  return [...generalMessages, { title: '', messages: [reference] }];
}

function ReviewButton({
  episodeId,
  onPress,
}: {
  episodeId: number;
  onPress?: () => void;
}) {
  const episodeIds = useMemo(() => [episodeId], [episodeId]);

  return (
    <div className={styles.action}>
      {onPress ? (
        <Button size={sizes.SMALL} onPress={onPress}>
          {translate('DownloadMatchImportEpisode')}
        </Button>
      ) : (
        <ReviewDownloadMatchesButton episodeIds={episodeIds}>
          {translate('DownloadMatchImportEpisode')}
        </ReviewDownloadMatchesButton>
      )}
    </div>
  );
}

function CheckDownloadsAction() {
  const isChecking = useIsCheckingDownloads();
  const { data } = useDownloadMatchStatus();
  const checkDownloads = useCheckDownloads();

  const handlePress = useCallback(() => {
    checkDownloads();
  }, [checkDownloads]);

  if (isChecking) {
    const { checked = 0, total = 0 } = data?.progress ?? {};

    return (
      <div className={styles.checking} role="status">
        <SpinnerIcon name={icons.SPINNER} isSpinning={true} size={12} />
        <span>
          {total
            ? translate('DownloadMatchProgress', {
                checked: checked + 1,
                total,
              })
            : translate('DownloadMatchProgressLibrary', { checked })}
        </span>
      </div>
    );
  }

  return (
    <div className={styles.action}>
      <Link className={styles.checkAction} onPress={handlePress}>
        {translate('DownloadMatchCheckFolder')}
      </Link>
    </div>
  );
}

function takeMessages(messages: StatusMessage[], count: number) {
  let remaining = count;

  return messages.reduce<StatusMessage[]>((acc, { title, messages: lines }) => {
    if (remaining > 0) {
      acc.push({ title, messages: lines.slice(0, remaining) });
      remaining -= lines.length;
    }

    return acc;
  }, []);
}

interface ReasonMessagesProps {
  messages: StatusMessage[];
  collapsedCount?: number;
}

function ReasonMessages({
  messages,
  collapsedCount = Infinity,
}: ReasonMessagesProps) {
  const [isExpanded, setIsExpanded] = useState(false);
  const count = messages.reduce((total, m) => total + m.messages.length, 0);
  // A button to show a single line would take as much space as the line
  const isCollapsible = count > collapsedCount + 1;
  const shownMessages =
    isCollapsible && !isExpanded
      ? takeMessages(messages, collapsedCount)
      : messages;

  const handleTogglePress = useCallback(() => {
    setIsExpanded((value) => !value);
  }, []);

  return (
    <>
      {shownMessages.map(({ title, messages: lines }, index) => (
        <div key={index} className={title ? styles.fileMessages : undefined}>
          {title ? <div className={styles.subject}>{title}</div> : null}

          {lines.map((line, lineIndex) => (
            <div key={lineIndex} className={styles.message}>
              {line}
            </div>
          ))}
        </div>
      ))}

      {isCollapsible ? (
        <Link
          className={styles.toggle}
          aria-expanded={isExpanded}
          onPress={handleTogglePress}
        >
          {isExpanded
            ? translate('ShowLess')
            : translate('ShowCountMore', { count: count - collapsedCount })}
        </Link>
      ) : null}
    </>
  );
}

function StatusReasons({
  className,
  reasons,
  packReference,
  collapsedCount,
  isInPopover = false,
  onReviewPress,
}: StatusReasonsProps) {
  const { shortDateFormat, timeFormat } = useUiSettingsValues();

  return (
    <ul
      className={classNames(
        styles.reasons,
        isInPopover && styles.inPopover,
        className
      )}
    >
      {reasons.map((reason) => {
        const {
          key,
          prefix,
          label,
          subject,
          date,
          isProblem,
          isImportable,
          importEpisodeId,
          canCheckDownloads,
          queueStatus,
        } = reason;
        const messages = getMessages(reason, packReference);

        if (queueStatus?.isSaidByLabel && !isInPopover) {
          return (
            <li
              key={key}
              className={classNames(
                styles.reason,
                styles.compact,
                isProblem && styles.problem
              )}
            >
              {prefix ? (
                <span className={styles.prefix}>{prefix}</span>
              ) : (
                <span className={styles.subject}>{subject}</span>
              )}

              <DownloadStatus status={queueStatus} />
            </li>
          );
        }

        return (
          <li
            key={key}
            className={classNames(
              styles.reason,
              isProblem && styles.problem,
              isImportable && styles.importable
            )}
          >
            {prefix || label || date || subject ? (
              <div>
                {prefix ? (
                  <span className={styles.prefix}>{prefix}</span>
                ) : null}

                {label ? <span className={styles.label}>{label}</span> : null}

                {date ? (
                  <span className={styles.date}>
                    {formatDateTime(date, shortDateFormat, timeFormat)}
                  </span>
                ) : null}

                {subject ? (
                  <span className={styles.subject}>{subject}</span>
                ) : null}
              </div>
            ) : null}

            <ReasonMessages
              messages={messages}
              collapsedCount={collapsedCount}
            />

            {importEpisodeId ? (
              <ReviewButton
                episodeId={importEpisodeId}
                onPress={onReviewPress}
              />
            ) : null}

            {canCheckDownloads ? <CheckDownloadsAction /> : null}
          </li>
        );
      })}
    </ul>
  );
}

export default StatusReasons;
