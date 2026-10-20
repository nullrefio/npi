import { Config } from '@remotion/cli/config'
Config.setVideoImageFormat('jpeg')
Config.setJpegQuality(96)
Config.setConcurrency(2)
Config.setOverwriteOutput(true)
Config.setDelayRenderTimeoutInMilliseconds(120000)
if (process.env.CHROME_PATH_REMOTION) Config.setBrowserExecutable(process.env.CHROME_PATH_REMOTION)
