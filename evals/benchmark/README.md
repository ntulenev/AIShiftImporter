# Paired import benchmark

The [answer key](expected.json) fixes the expected draft rows and business decisions before inference. Only the files in [files](files) go through the upload endpoint. Each mode starts with a fresh calendar and the demo employee directory. Rows are compared as multisets. Unknown values must remain empty.

Cases 01–06 contain complete schedules, including a nonstandard CSV, a workbook with a legend, repeated assignments and an overnight handover. Cases 07–10 need review for different reasons. E999 is absent from the directory, an end time is missing, the workbook has no definition for Z, and the synthetic image needs human confirmation under the current evidence rules. The image is a rendered notice with a slight rotation. It does not test camera noise or handwriting.

The ten files are a small, deliberately selected regression set. The CSV and night workbook also appear in the existing samples. Use a separate representative holdout set before making deployment decisions.
