// Writes writer-sample-java.ipf, the output of the Java writer for writer-sample.ipf, the reference of
// InstrumentProfileWriterTests. Run from this directory with the dxfeed-api, dxlib and qds jars of QDS 3.359:
//   jshell --class-path "dxfeed-api-3.359.jar;dxlib-3.359.jar;qds-3.359.jar" \
//       -R-Din=writer-sample.ipf -R-Dout=writer-sample-java.ipf writer-sample-java.jsh
import com.dxfeed.ipf.*;
var profiles = new InstrumentProfileReader().readFromFile(System.getProperty("in"));
new InstrumentProfileWriter().writeToFile(System.getProperty("out"), profiles);
/exit
