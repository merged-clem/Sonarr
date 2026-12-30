import React from 'react';
import Label from 'Components/Label';
import { kinds } from 'Helpers/Props';
import translate from 'Utilities/String/translate';
import { FAIL_DOWNLOADS } from '../failDownloads';
import styles from './FailDownloadsLabels.module.css';

function FailDownloadsLabels({ values }: { values: number[] | undefined }) {
  if (!values) {
    return (
      <span className={styles.muted}>
        {translate('FailDownloadsNotSupported')}
      </span>
    );
  }

  if (!values.length) {
    return (
      <Label kind={kinds.WARNING}>{translate('FailDownloadsNotSet')}</Label>
    );
  }

  return (
    <div className={styles.labels}>
      {FAIL_DOWNLOADS.filter(({ value }) => values.includes(value)).map(
        ({ value, label }) => (
          <Label key={value} dot={false}>
            {translate(label)}
          </Label>
        )
      )}
    </div>
  );
}

export default FailDownloadsLabels;
