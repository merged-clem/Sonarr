import classNames from 'classnames';
import React, { ReactNode, useMemo } from 'react';
import ReviewDownloadMatchesButton from 'DownloadMatch/ReviewDownloadMatchesButton';
import { useUiSettingsValues } from 'Settings/UI/useUiSettings';
import formatDateTime from 'Utilities/Date/formatDateTime';
import translate from 'Utilities/String/translate';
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

function ReviewButton({ episodeId }: { episodeId: number }) {
  const episodeIds = useMemo(() => [episodeId], [episodeId]);

  return (
    <div className={styles.action}>
      <ReviewDownloadMatchesButton episodeIds={episodeIds}>
        {translate('DownloadMatchImportEpisode')}
      </ReviewDownloadMatchesButton>
    </div>
  );
}

function StatusReasons({
  className,
  reasons,
  packReference,
}: StatusReasonsProps) {
  const { shortDateFormat, timeFormat } = useUiSettingsValues();

  return (
    <ul className={classNames(styles.reasons, className)}>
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
        } = reason;
        const messages = getMessages(reason, packReference);

        return (
          <li
            key={key}
            className={classNames(
              styles.reason,
              isProblem && styles.problem,
              isImportable && styles.importable
            )}
          >
            <div>
              {prefix ? <span className={styles.prefix}>{prefix}</span> : null}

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

            {messages.map(({ title, messages: lines }, index) => (
              <div
                key={index}
                className={title ? styles.fileMessages : undefined}
              >
                {title ? <div className={styles.subject}>{title}</div> : null}

                {lines.map((line, lineIndex) => (
                  <div key={lineIndex} className={styles.message}>
                    {line}
                  </div>
                ))}
              </div>
            ))}

            {importEpisodeId ? (
              <ReviewButton episodeId={importEpisodeId} />
            ) : null}
          </li>
        );
      })}
    </ul>
  );
}

export default StatusReasons;
